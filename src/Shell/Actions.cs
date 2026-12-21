using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace GuoGuo
{
    internal sealed partial class Launcher
    {
        // Only messages from the packaged launcher document reach this dispatcher.
        async void HandleMessage(string json)
        {
            try
            {
                var message = Store.Json.Deserialize<Dictionary<string, object>>(json);
                string action = message["action"] as string;
                object payload = message["value"];
                string value = payload as string;
                switch (action)
                {
                    case "ready":
                        bool firstLoad = !Ready;
                        Ready = true;
                        State();
                        if (!firstLoad) break;
                        Notice(store.Warning);
                        // Leave the WebView message callback before Windows asks for elevation.
                        if (P.autoGameKeys && !testing) BeginInvoke(new Action(() => SwitchGameKeys(true)));
                        await StartupCheck();
                        break;
                    case "checkUpdate": await CheckUpdate(false); break;
                    case "installUpdate": await CheckUpdate(true); break;
                    case "cancelUpdate": if (updateRequest!=null && !preparingUpdate) updateRequest.Cancel(); break;
                    case "releasePage": ReleasePage(); break;
                    case "close": Close(); break;
                    case "min": WindowState = FormWindowState.Minimized; break;
                    case "max": ToggleMax(); break;
                    case "drag":
                        if (WindowState == FormWindowState.Normal)
                        {
                            ReleaseCapture();
                            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                        }
                        break;
                    case "prefs":
                        var next = Store.Json.ConvertToType<Preferences>(payload);
                        next.dialog = next.dialog && P.dialog;
                        next.selectOptions = next.selectOptions && P.selectOptions;
                        int count = next.pauseKeywords == null ? 0 : next.pauseKeywords.Length;
                        Change(next);
                        if (next.pauseKeywords.Length < count) Notice("已忽略重复或无效的关键词");
                        break;
                    case "keys":
                        var keys = Store.Json.ConvertToType<Dictionary<string,string>>(payload);
                        string error = Hotkeys.Validate(keys);
                        if (error != null) { Notice(error); return; }
                        P.keys = keys; Change(P); Notice("快捷键已保存"); break;
                    case "resetKeys": P.keys = Hotkeys.Defaults; Change(P); break;
                    case "resetMaps": P.gameMap = new MapRegion(); Change(P); break;
                    case "login": Login(); break;
                    case "gameKeys": SwitchGameKeys(); break;
                    case "pickMap": ChooseAtlas(false); break;
                    case "autoMap": ChooseAtlas(true); break;
                    case "downloadMap": await InstallAtlas(null); break;
                    case "importMap": await ImportAtlas(); break;
                    case "layerReady": browserLayers.Complete(message); break;
                    case "mapFolder": ChooseMapFolder(); break;
                    case "cancelMap": if (mapTransfer != null) mapTransfer.Cancel(); break;
                    case "controllerMaps":
                        P.gameMap = new MapRegion { x=10.83, y=12.59, size=16.48 }; Change(P); break;
                    case "gamePath": PickGame(); break;
                    case "startGame": StartGame(); break;
                    case "avatar": PickAvatar(); break;
                    case "restoreAvatar":
                        Data.avatar = null; LoadAvatar(); Save(); State(); break;
                    case "consent":
                        bool options = value == "selectOptions";
                        if (!Confirm(options ? "普通选项持续显示时，锅锅会间隔按 F 选择默认选项，可能连续选中剧情选项。允许自动选择普通选项吗？" :
                            "此功能会在识别到对话时向游戏发送鼠标点击，可能误操作或违反游戏规则。是否允许通过快捷键启用？"))
                            break;
                        if (options) P.selectOptions = true;
                        else P.dialog = true;
                        Change(P); break;
                    case "launch": Launch(value); break;
                    case "demo": Launch("https://www.bilibili.com/video/BV1ssmozgE9k/"); break;
                    case "local": Pick(false); break;
                    case "subtitles": Pick(true); break;
                    case "focus": FocusPlayer(); break;
                    case "command": Transport(value); break;
                    case "open": case "remove": case "favorite": Item(action, value); break;
                    case "clear":
                        if (!Confirm("清除未收藏的历史记录？正在播放的攻略会保留。")) break;
                        Data.items.RemoveAll(x => !x.favorite && current != x);
                        Save(); State(); break;
                    case "preview":
                        Preview(value == "near" ? IndicatorSample.Nearby : IndicatorSample.Overview); break;
                    case "badgeSamples":
                        Send(new { type="badgeSamples", normal=BadgeImage(false), near=BadgeImage(true) });
                        break;
                    case "resetBadge":
                        P.badgeOpacity = Preferences.DefaultBadgeOpacity;
                        P.nearBadgeOpacity = Preferences.DefaultNearBadgeOpacity;
                        Change(P); break;
                    case "cue": Cue(value, false, true); break;
                    case "calibrate":
                        if (player == null || !player.Visible) { Notice("请先打开视频并显示浮窗"); break; }
                        using (Bitmap frame = await player.CaptureSourceAsync())
                        using (var buffer = new MemoryStream())
                        {
                            if (frame == null) { Notice("暂时无法读取视频，请在播放后重试"); break; }
                            frame.Save(buffer, ImageFormat.Jpeg);
                            Send(new { type="frame", uri="data:image/jpeg;base64," + Convert.ToBase64String(buffer.ToArray()) });
                        }
                        break;
                    case "folder":
                        Process.Start(new ProcessStartInfo(store.Root) { UseShellExecute=true }); break;
                    case "move": MoveStorage(); break;
                }
            }
            catch (Exception e) { Notice("未能完成操作 · " + e.Message); }
        }

        void Item(string action, string source)
        {
            // A part change can merge or reorder rows while a click is in flight.
            Entry item = Data.Find(source);
            if (item == null) return;
            if (action == "open")
            {
                if (current == item) FocusPlayer();
                else Launch(item.source);
                return;
            }
            if (action == "favorite") item.favorite = !item.favorite;
            else
            {
                if (!Confirm(RemovalPrompt(item,item == current))) return;
                if (item == current && player != null) player.Close();
                Data.items.Remove(item);
            }
            Save(); State();
        }

        internal static string RemovalPrompt(Entry item, bool playing)
        {
            string question = item.favorite ? "移除这条播放记录并取消收藏？" : "移除这条播放记录？";
            string detail = Path.IsPathRooted(item.source)
                ? "保留你打开的本地视频文件。"
                : "仅移除锅锅中的链接和播放进度。在线播放不会下载视频文件。";
            return question + (playing ? " 当前浮窗也会关闭。" : "") + "\n" + detail;
        }

        bool Confirm(string prompt)
        {
            return MessageBox.Show(this, prompt, "锅锅", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        void MoveStorage()
        {
            using (var picker = new FolderBrowserDialog { Description = "选择已有攻略库或上级目录。新数据会放在 GuoGuoData 子目录。" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                string dest = File.Exists(Path.Combine(picker.SelectedPath,"library.json")) ? picker.SelectedPath :
                    Path.Combine(picker.SelectedPath, "GuoGuoData");
                bool exists = File.Exists(Path.Combine(dest, "library.json"));
                if (!Confirm((exists ? "已有攻略库。重启后改用已有记录？" : "复制配置和攻略库到新目录，重启后生效。继续吗？") +
                    "\n" + dest + "\n旧目录会保留。浏览器登录状态不会迁移。")) return;
                CaptureProgress();
                store.Save();
                if (store.Choose(dest, exists))
                {
                    MessageBox.Show(this, "目录已保存，请重新打开锅锅。", "切换存储位置");
                    Close();
                }
                else Notice("已在使用该目录");
            }
        }

        void Pick(bool subtitles)
        {
            if (subtitles && player == null) { Notice("请先打开攻略视频，再导入字幕"); return; }
            using (var picker = new OpenFileDialog())
            {
                picker.Filter = subtitles ? "字幕文件|*.srt;*.vtt;*.json" : "视频文件|*.mp4;*.webm;*.m4v;*.mov;*.ogv;*.mkv";
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (subtitles && player != null) player.ImportSubtitles(picker.FileName);
                else if (!subtitles) Launch(picker.FileName);
            }
        }
    }
}
