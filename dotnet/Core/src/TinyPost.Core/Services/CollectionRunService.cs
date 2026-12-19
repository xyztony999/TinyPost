using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;

namespace TinyPost.Core.Services;

/// <summary>集合运行编排实现：按 sort_order 串行、runEnabled 过滤、非 2xx/二进制即止、提取写回、单飞守卫与取消结果（TP-BR-06）。</summary>
internal sealed class CollectionRunService : ICollectionRunService
{
    private const string RunRequestId = "collection-run";

    private readonly CollectionService _collections;
    private readonly IRequestExecutionService _requests;
    private readonly IEnvironmentService _environments;
    private int _running;

    public CollectionRunService(
        CollectionService collections,
        IRequestExecutionService requests,
        IEnvironmentService environments)
    {
        _collections = collections;
        _requests = requests;
        _environments = environments;
    }

    public async Task<CollectionRunResult> RunAsync(
        RunCollectionInput input,
        IProgress<RunProgressEvent>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        input ??= new RunCollectionInput();
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            throw new TinyPostException(ErrorCodes.RunAlreadyRunning, "已有集合运行正在进行");
        }
        try
        {
            // 初始化前置（未初始化时由服务抛出 TP_CORE_NOT_INITIALIZED）；前置校验使用本地只读快照，取消在步骤间生效
            var activeEnv = await _environments.GetActiveAsync(CancellationToken.None).ConfigureAwait(false);
            if (activeEnv == null)
            {
                throw new TinyPostException(ErrorCodes.EnvNoActive, "没有活动环境");
            }

            var collections = await _collections.ListAsync(CancellationToken.None).ConfigureAwait(false);
            var collection = collections.FirstOrDefault(item => item.Id == input.CollectionId);
            if (collection == null)
            {
                throw new TinyPostException(ErrorCodes.CollectionNotFound, "目标集合不存在");
            }

            var requests = await _collections.ListRequestsAsync(input.CollectionId, CancellationToken.None).ConfigureAwait(false);
            if (requests.Count == 0)
            {
                throw new TinyPostException(ErrorCodes.RunCollectionEmpty, "集合里没有请求");
            }
            var runnable = requests.Where(item => item.Meta.RunEnabled).ToList();
            if (runnable.Count == 0)
            {
                throw new TinyPostException(ErrorCodes.RunNoRequests, "没有参与运行的请求");
            }

            var steps = new List<RunStepResult>();
            var status = CollectionRunStatus.Running;
            var cancelled = false;
            EnvironmentInfo? updatedEnvironment = null;

            foreach (var request in runnable)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    cancelled = true;
                    status = CollectionRunStatus.Cancelled;
                    break;
                }

                var sendingStep = new RunStepResult
                {
                    SavedId = request.Id,
                    Name = request.Name,
                    Method = request.Method,
                    StepStatus = RunStepStatus.Sending,
                };
                progress?.Report(new RunProgressEvent(input.CollectionId, collection.Name, CollectionRunStatus.Running, sendingStep, false));

                var definition = new RequestDefinition
                {
                    Method = request.Method,
                    Url = request.Url,
                    Headers = request.Headers,
                    Body = request.Body,
                    Auth = request.Auth,
                    Query = request.Query,
                    Meta = request.Meta,
                };

                try
                {
                    var result = await _requests.SendAsync(new SendRequestInput
                    {
                        Definition = definition,
                        RequestId = RunRequestId,
                        TlsPassphrase = input.TlsPassphrase,
                    }, cancellationToken).ConfigureAwait(false);
                    var response = result.Response;
                    var ok = response.Status >= 200 && response.Status < 300;
                    var stepStatus = ok && !response.Binary ? RunStepStatus.Succeeded : RunStepStatus.Stopped;
                    var step = new RunStepResult
                    {
                        SavedId = request.Id,
                        Name = request.Name,
                        Method = request.Method,
                        Status = response.Status,
                        DurationMs = response.DurationMs,
                        Error = null,
                        Stopped = stepStatus == RunStepStatus.Stopped,
                        Binary = response.Binary,
                        ContentType = response.ContentType,
                        SizeBytes = response.SizeBytes,
                        StepStatus = stepStatus,
                        ExtractionHits = result.ExtractionHits ?? Array.Empty<ExtractionHit>(),
                    };
                    steps.Add(step);
                    if (result.UpdatedEnvironment != null) updatedEnvironment = result.UpdatedEnvironment;
                    progress?.Report(new RunProgressEvent(input.CollectionId, collection.Name, CollectionRunStatus.Running, step, false));
                    if (stepStatus != RunStepStatus.Succeeded)
                    {
                        status = CollectionRunStatus.Stopped;
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    var stopStep = new RunStepResult
                    {
                        SavedId = request.Id,
                        Name = request.Name,
                        Method = request.Method,
                        Error = "已取消",
                        Stopped = true,
                        StepStatus = RunStepStatus.Cancelled,
                    };
                    steps.Add(stopStep);
                    progress?.Report(new RunProgressEvent(input.CollectionId, collection.Name, CollectionRunStatus.Running, stopStep, false));
                    cancelled = true;
                    status = CollectionRunStatus.Cancelled;
                    break;
                }
                catch (TinyPostException ex)
                {
                    var failStep = new RunStepResult
                    {
                        SavedId = request.Id,
                        Name = request.Name,
                        Method = request.Method,
                        Error = ex.Message,
                        Stopped = true,
                        StepStatus = RunStepStatus.Failed,
                    };
                    steps.Add(failStep);
                    progress?.Report(new RunProgressEvent(input.CollectionId, collection.Name, CollectionRunStatus.Running, failStep, false));
                    status = CollectionRunStatus.Stopped;
                    break;
                }
            }

            if (status == CollectionRunStatus.Running)
            {
                status = CollectionRunStatus.Completed;
            }
            var summary = BuildSummary(collection.Name, status, cancelled, steps);
            var lastStep = steps.Count > 0 ? steps[^1] : null;
            progress?.Report(new RunProgressEvent(input.CollectionId, collection.Name, status, lastStep, true));
            return new CollectionRunResult(
                input.CollectionId,
                collection.Name,
                status,
                cancelled,
                steps,
                summary,
                updatedEnvironment);
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    private static string BuildSummary(string collectionName, CollectionRunStatus status, bool cancelled, List<RunStepResult> steps)
    {
        if (cancelled || status == CollectionRunStatus.Cancelled)
        {
            return $"已取消「{collectionName}」";
        }
        var stopped = steps.FirstOrDefault(step => step.Stopped);
        if (stopped != null)
        {
            var detail = !string.IsNullOrEmpty(stopped.Error)
                ? stopped.Error
                : stopped.Status.HasValue ? stopped.Status.Value.ToString() : "";
            return detail.Length > 0
                ? $"已停止：{stopped.Name}（{detail}）"
                : $"已停止：{stopped.Name}";
        }
        return $"已跑完「{collectionName}」";
    }
}
