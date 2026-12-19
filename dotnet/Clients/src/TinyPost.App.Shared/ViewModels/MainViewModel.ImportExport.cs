using TinyPost.App.Shared.Display;
using TinyPost.Core.Abstractions;
using TinyPost.Core.Models;

namespace TinyPost.App.Shared.ViewModels;

/// <summary>导入（A-45）、备份（A-46）、恢复（A-47）。</summary>
public sealed partial class MainViewModel
{
    private async Task ImportFileAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var path = await PickFileAsync(new OpenFileDialogOptions("导入文件", JsonFilters()));
            if (path is null)
            {
                ShowToast("已取消导入");
                return;
            }

            ParsedImport parsed;
            try
            {
                parsed = await _core.ImportExport.ParseImportFileAsync(path);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
                return;
            }
            catch (Exception)
            {
                ShowToast("导入文件读取失败，请重试", UiTone.Danger);
                return;
            }

            if (parsed is ParsedPortableBackup)
            {
                var confirmed = await ConfirmAsync(
                    "导入备份",
                    "将导入备份中的集合和环境，不会删除现有数据。完整数据库请用「恢复」。继续？",
                    "继续",
                    "取消",
                    isDanger: false);
                if (!confirmed) return;
            }

            ImportApplyResult result;
            try
            {
                result = await _core.ImportExport.ApplyImportAsync(parsed);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
                return;
            }
            catch (Exception)
            {
                ShowToast("导入失败，请重试", UiTone.Danger);
                return;
            }

            if (result.CollectionId is long newCollectionId) ExpandCollection(newCollectionId);
            await RefreshCollectionsAsync();
            await RefreshSavedRequestsAsync();
            await RefreshEnvironmentsAsync();

            if (result.AppliedSettings is not null)
            {
                try
                {
                    var settings = await _core.Settings.GetAsync();
                    ApplySettings(settings);
                }
                catch (TinyPostException ex)
                {
                    ShowToast(ex.Message, UiTone.Danger);
                }
                catch (Exception)
                {
                    ShowToast("设置刷新失败，请重试", UiTone.Danger);
                }
            }

            if (SelectedSidebarTabIndex != 0) SelectedSidebarTabIndex = 0;
            RebuildCollectionNodes();
            RebuildHistoryNodes();

            var message = parsed switch
            {
                ParsedPortableBackup => "已导入备份中的集合和环境",
                ParsedPostmanCollection => $"已导入 {result.ImportedRequests} 个请求",
                ParsedPortableCollection => $"已导入 {result.ImportedRequests} 个请求",
                ParsedPostmanEnvironment postmanEnvironment => $"已导入环境「{postmanEnvironment.Data.Name}」",
                ParsedPortableEnvironment portableEnvironment => $"已导入环境「{portableEnvironment.Data.Name}」",
                _ => $"已导入 {result.ImportedRequests} 个请求",
            };
            ShowToast(message, UiTone.Success);
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task BackupAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var fileName = $"tinypost-backup-{DateTime.Now:yyyy-MM-dd-HH-mm-ss}.db";
            var path = await _fileDialog.SaveFileAsync(new SaveFileDialogOptions("备份数据库", fileName, DbFilters()));
            if (path is null)
            {
                ShowToast("已取消备份");
                return;
            }
            await _core.ImportExport.BackupDatabaseAsync(path);
            ShowToast("已备份全部数据", UiTone.Success);
        }
        catch (TinyPostException ex)
        {
            ShowToast(ex.Message, UiTone.Danger);
        }
        catch (Exception)
        {
            ShowToast("备份失败，请重试", UiTone.Danger);
        }
        finally
        {
            IsMutating = false;
        }
    }

    private async Task RestoreAsync()
    {
        if (!CanMutate) return;
        IsMutating = true;
        try
        {
            var confirmed = await ConfirmAsync(
                "恢复数据库",
                "恢复将用备份覆盖当前全部本地数据（集合、环境、历史、设置），且不能撤销。确定继续？",
                "恢复",
                "取消",
                isDanger: true);
            if (!confirmed) return;

            var path = await _fileDialog.OpenFileAsync(new OpenFileDialogOptions("恢复数据库", DbFilters()));
            if (path is null)
            {
                ShowToast("已取消恢复");
                return;
            }

            IsRestoring = true;
            try
            {
                await _core.ImportExport.RestoreDatabaseAsync(path);

                _tlsPassphrases.Clear();
                _selectedRequestId = null;
                _selectedHistoryId = null;
                _expandedCollectionIds.Clear();
                _initialExpandDone = false;
                Editor.ResetToInitialDraft();
                Editor.SetPreviewResponse(null, false);
                Response.Reset();
                RunPanel.Reset();

                var settings = await _core.Settings.GetAsync();
                ApplySettings(settings);
                var environments = await _core.Environments.EnsureDefaultEnvironmentAsync();
                ApplyEnvironments(environments);
                var collections = await _core.Collections.ListAsync();
                var requests = await _core.Collections.ListRequestsAsync(null);
                var history = await _core.History.ListAsync(50);
                ApplyCollections(collections);
                ApplySavedRequests(requests);
                ApplyHistory(history);
                ShowToast("已从备份恢复", UiTone.Success);
            }
            catch (TinyPostException ex)
            {
                ShowToast(ex.Message, UiTone.Danger);
            }
            catch (Exception)
            {
                ShowToast("恢复失败，请重试", UiTone.Danger);
            }
            finally
            {
                IsRestoring = false;
            }
        }
        finally
        {
            IsMutating = false;
        }
    }
}
