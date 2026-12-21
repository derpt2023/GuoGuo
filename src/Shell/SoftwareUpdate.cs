using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        ReleaseInfo available;
        CancellationTokenSource updateRequest;
        string updateStatus="";
        bool updateStarted, preparingUpdate;

        object UpdateStateInfo()
        {
            return new {
                version=ReleaseInfo.Current.ToString(3), arch=ReleaseInfo.Architecture,
                latest=available==null ? "" : available.Version.ToString(3),
                busy=updateRequest!=null, canCancel=updateRequest!=null && !preparingUpdate,
                status=updateStatus
            };
        }

        void UpdateNotice(string message)
        {
            updateStatus=message;
            if (!closing) Send(new { type="softwareUpdate", update=UpdateStateInfo() });
        }

        async Task StartupCheck()
        {
            if (testing || updateStarted || !P.autoUpdate) return;
            await Task.Delay(1800);
            if (!closing && !updateStarted && P.autoUpdate) await CheckUpdate(false);
        }

        async Task CheckUpdate(bool install)
        {
            if (updateRequest!=null || closing) return;
            var release=available;
            if (install)
            {
                if (release==null || testing) return;
                if (mapTransfer!=null) { Notice("请先完成或取消地图下载"); return; }
                if (!Confirm("下载并安装锅锅 "+release.Version.ToString(3)+"？\n校验通过后会关闭浮窗，在原目录更新并重启锅锅。攻略库和设置将保留。")) return;
            }
            updateStarted=true;
            var request=updateRequest=new CancellationTokenSource();
            string result="";
            UpdateNotice(install ? "正在下载并校验更新包…" : "正在检查 GitHub 发行版…");
            try
            {
                if (install)
                {
                    var zip=await ReleaseClient.Download(release,request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if (closing) return;
                    if (mapTransfer!=null) { result="请先完成地图下载再更新"; return; }
                    preparingUpdate=true;
                    UpdateNotice("正在准备更新，完成后自动重启…");
                    await UpdateSession.Begin(zip,release.Hash,release.Version);
                    preparingUpdate=false;
                    Close();
                }
                else
                {
                    var latest=await ReleaseClient.Check(request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    available=latest;
                    result=latest==null ? "已是最新版本" : "可更新至 v"+latest.Version.ToString(3);
                }
            }
            catch (OperationCanceledException) { result=request.IsCancellationRequested ? "已取消" : "连接超时，请稍后重试"; }
            catch (HttpRequestException) { result="无法连接 GitHub，请检查网络后重试"; }
            catch (InvalidDataException ex) { result=ex.Message; }
            catch (UnauthorizedAccessException) { result="当前目录不可写，请将锅锅移至可写目录"; }
            catch (Exception ex) { result=(install ? "无法准备更新 · " : "检查失败 · ")+ex.Message; }
            finally
            {
                preparingUpdate=false;
                updateRequest=null;
                request.Dispose();
                UpdateNotice(result);
            }
        }

        void ReleasePage()
        {
            Process.Start(new ProcessStartInfo(ReleaseInfo.Page+"/latest") { UseShellExecute=true });
        }
    }
}
