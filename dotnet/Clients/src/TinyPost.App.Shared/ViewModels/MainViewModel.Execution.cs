using TinyPost.App.Shared.Display;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;
using TinyPost.Core.Utilities;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>P-01 请求执行（A-21/A-22）、响应另存（A-26）、集合运行（A-29/A-30/A-31）。</summary>
public sealed partial class MainViewModel
{
    private const string ComposerRequestId = "composer";
    private const string RunRequestId = "collection-run";

    // ---------- A-21 / A-22 发送与取消 ----------

    public async Task SendAsync()
    {
        if (!CanSend) return;
        var definition = Editor.BuildDefinition();
        var activeEnv = ActiveEnvironment;
        string? passphrase = null;
        if (activeEnv is not null &&
            _tlsPassphrases.TryGetValue(activeEnv.Id, out var storedPassphrase) &&
            !string.IsNullOrEmpty(storedPassphrase))
        {
            passphrase = storedPassphrase;
        }

        var cts = new CancellationTokenSource();
        _sendCts = cts;
        IsSending = true;
        Response.BeginSending();
        try
        {
            var result = await _core.Requests.SendAsync(
                new SendRequestInput
                {
                    Definition = definition,
                    RequestId = ComposerRequestId,
                    TlsPassphrase = passphrase,
                },
                cts.Token);
            Response.ShowResponse(result.Response);
            Response.SetExtractionHits(result.ExtractionHits ?? Array.Empty<ExtractionHit>());
            Editor.SetPreviewResponse(result.Response.Binary ? null : result.Response.Body, result.Response.Binary);
            await RefreshHistoryAsync();
            await RefreshEnvironmentsAsync();
        }
        catch (OperationCanceledException)
        {
            Response.ShowCancelled();
        }
        catch (TinyPostException ex)
        {
            Response.ShowError(ex.Message);
            Editor.SetPreviewResponse(null, false);
        }
        catch (Exception)
        {
            Response.ShowError("发送失败，请重试");
            Editor.SetPreviewResponse(null, false);
        }
        finally
        {
            Response.SetSending(false);
            IsSending = false;
            _sendCts = null;
            cts.Dispose();
        }
    }

    private void CancelSend()
    {
        if (!IsSending) return;
        try
        {
            _core.Http.Cancel(ComposerRequestId);
        }
        catch
        {
            // 无在途请求或取消失败：忽略，CTS 仍会中止等待
        }
        try
        {
            _sendCts?.Cancel();
        }
        catch
        {
            // 已释放则忽略
        }
    }

    // ---------- A-26 响应另存为 ----------

    private async Task SaveResponseFileAsync()
    {
        if (!CanMutate) return;
        var payload = Response.Payload;
        if (payload is null) return;
        IsMutating = true;
        try
        {
            var stamp = DateTimeOffset.Now.ToUnixTimeMilliseconds();
            if (payload.Binary)
            {
                var extension = ContentTypeHelper.ExtensionForContentType(payload.ContentType);
                var path = await _fileDialog.SaveFileAsync(new SaveFileDialogOptions(
                    "保存原始响应",
                    $"tinypost-{payload.Status}-{stamp}.{extension}",
                    new[] { new FileDialogFilter("所有文件", new[] { "*" }) }));
                if (path is null)
                {
                    ShowToast("已取消保存");
                    return;
                }
                var saved = await _core.Http.SaveBinaryResponseAsync(ComposerRequestId, path);
                ShowToast(
                    saved ? "已保存原始响应" : "无法保存原始响应",
                    saved ? UiTone.Success : UiTone.Warning);
                return;
            }

            var body = payload.Body ?? "";
            var textExtension = ResponseBodyFormatter.LooksLikeJson(body)
                ? "json"
                : ResponseBodyFormatter.LooksLikeXml(body)
                    ? "xml"
                    : "txt";
            var textPath = await _fileDialog.SaveFileAsync(new SaveFileDialogOptions(
                "保存响应",
                $"tinypost-{payload.Status}-{stamp}.{textExtension}",
                new[]
                {
                    new FileDialogFilter("文本", new[] { "txt", "json", "xml", "html", "csv" }),
                    new FileDialogFilter("所有文件", new[] { "*" }),
                }));
            if (textPath is null)
            {
                ShowToast("已取消保存");
                return;
            }
            await _core.ImportExport.SaveTextFileAsync(textPath, body);
            ShowToast("已保存到文件", UiTone.Success);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("保存文件失败，请重试", UiTone.Danger);
        }
        finally
        {
            IsMutating = false;
        }
    }

    // ---------- A-29 / A-30 / A-31 集合运行 ----------

    private async Task RunCollectionAsync(CollectionNodeViewModel node)
    {
        if (!CanMutate) return;
        var collection = _collections.FirstOrDefault(c => c.Id == node.Id);
        if (collection is null)
        {
            await RefreshCollectionsAsync();
            return;
        }

        var activeEnv = ActiveEnvironment;
        string? passphrase = null;
        if (activeEnv is not null &&
            _tlsPassphrases.TryGetValue(activeEnv.Id, out var storedPassphrase) &&
            !string.IsNullOrEmpty(storedPassphrase))
        {
            passphrase = storedPassphrase;
        }

        var cts = new CancellationTokenSource();
        _runCts = cts;
        IsRunRunning = true;
        RunPanel.BeginRun(collection.Id, collection.Name);
        IProgress<RunProgressEvent> progress = SynchronizationContext.Current is { } context
            ? new SerialProgress<RunProgressEvent>(context, p => RunPanel.ApplyProgress(p))
            : new InlineProgress<RunProgressEvent>(p => RunPanel.ApplyProgress(p));
        try
        {
            var result = await _core.CollectionRuns.RunAsync(
                new RunCollectionInput(collection.Id, passphrase),
                progress,
                cts.Token);
            RunPanel.Complete(result);
            var tone = result.Status switch
            {
                CollectionRunStatus.Completed => UiTone.Success,
                CollectionRunStatus.Stopped => UiTone.Warning,
                _ => UiTone.Neutral,
            };
            ShowToast(result.Summary, tone);
            await RefreshHistoryAsync();
            await RefreshEnvironmentsAsync();
        }
        catch (TinyPostException ex)
        {
            RunPanel.Reset();
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (OperationCanceledException)
        {
            RunPanel.CompleteCancelled(collection.Name);
            ShowToast(RunPanel.Summary, UiTone.Neutral);
            await RefreshHistoryAsync();
            await RefreshEnvironmentsAsync();
        }
        catch (Exception)
        {
            RunPanel.Reset();
            ShowToast("集合运行失败，请重试", UiTone.Danger);
        }
        finally
        {
            IsRunRunning = false;
            _runCts = null;
            cts.Dispose();
        }
    }

    private void AbortRun()
    {
        if (!IsRunRunning) return;
        try
        {
            _runCts?.Cancel();
        }
        catch
        {
            // 已释放则忽略
        }
    }

    private void CloseRunPanel()
    {
        if (RunPanel.IsRunning) return;
        RunPanel.Hide();
    }

    /// <summary>无同步上下文时（测试/控制台）按 Core 报告顺序同步应用进度。</summary>
    private sealed class InlineProgress<T> : IProgress<T>
    {
        private readonly Action<T> _handler;

        public InlineProgress(Action<T> handler) => _handler = handler;

        public void Report(T value) => _handler(value);
    }

    /// <summary>有同步上下文（双端 UI 线程）时通过单个有序投递链回到 UI 线程，避免并发回调乱序。</summary>
    private sealed class SerialProgress<T> : IProgress<T>
    {
        private readonly SynchronizationContext _context;
        private readonly Action<T> _handler;
        private readonly object _gate = new();
        private readonly Queue<T> _queue = new();
        private bool _pumping;

        public SerialProgress(SynchronizationContext context, Action<T> handler)
        {
            _context = context;
            _handler = handler;
        }

        public void Report(T value)
        {
            lock (_gate)
            {
                _queue.Enqueue(value);
                if (_pumping) return;
                _pumping = true;
            }
            PostNext();
        }

        private void PostNext()
        {
            _context.Post(_ =>
            {
                T item;
                lock (_gate)
                {
                    if (_queue.Count == 0)
                    {
                        _pumping = false;
                        return;
                    }
                    item = _queue.Dequeue();
                }
                try
                {
                    _handler(item);
                }
                catch
                {
                    // 进度呈现失败不中断运行
                }
                finally
                {
                    PostNext();
                }
            }, null);
        }
    }
}
