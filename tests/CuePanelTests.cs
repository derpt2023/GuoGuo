using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace GuoGuo
{
    internal static class CuePanelTests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("Cue panel: " + name);
        }

        // The UI updates prefs locally. Wait for the launcher's response
        // before reading the file or sending another edit.
        static async Task Change(CoreWebView2 core, string script)
        {
            await core.ExecuteScriptAsync("window.beforeCueEdit = data; " + script);
            for (int i = 0; i < 50; i++)
            {
                if (await core.ExecuteScriptAsync("data !== window.beforeCueEdit") == "true") return;
                await Task.Delay(40);
            }
            throw new Exception("Cue panel did not save: " + script);
        }

        public static async Task Preview(CoreWebView2 core, string root)
        {
            await core.ExecuteScriptAsync("go('tools'); $('[data-value=captions]').click(); $('#page').scrollTop = 0");
            await Task.Delay(200);
            Check(await core.ExecuteScriptAsync(@"
                Array.from(document.querySelectorAll('.pause-tag'), t => t.textContent).join() === '暂停,清怪,镇守' &&
                $('[data-field=pauseDelay]').valueAsNumber === 0 && $('#page').scrollWidth === $('#page').clientWidth"
            ) == "true", "default layout");
            using (var file = File.Create(".cache/cues.png"))
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);

            Check(await core.ExecuteScriptAsync(@"
                $('#pause-keyword').focus();
                $('#pause-keyword').value = '开宝箱';
                $('#pause-keyword').dispatchEvent(new KeyboardEvent('keydown', { key:'Enter', isComposing:true }));
                prefs.pauseKeywords.length === 3 && $('#pause-keyword').value === '开宝箱'"
            ) == "true", "IME confirmation");
            await Change(core, "$('#pause-keyword').dispatchEvent(new KeyboardEvent('keydown', { key:'Enter' }))");
            Check(await core.ExecuteScriptAsync(@"
                document.activeElement === $('#pause-keyword') && $('#pause-keyword').value === '' &&
                document.querySelectorAll('.pause-tag').length === 4"
            ) == "true", "add and keep focus");
            Check(await core.ExecuteScriptAsync(@"
                $('#pause-keyword').value = '开 宝 箱'; $('#add-keyword').click(); prefs.pauseKeywords.length === 4"
            ) == "true", "duplicate keyword");

            const string delay = "$('[data-field=pauseDelay]')";
            const string commit = delay + ".dispatchEvent(new Event('change', { bubbles:true }))";
            await Change(core, "$('#cue').value = '测试草稿'; " + delay + ".value = 1.5; " + commit);
            await Change(core, "$('.pause-tag button').click()");
            var saved = new Store(root).Data.prefs;
            Check(saved.pauseDelay == 1.5 && saved.pauseKeywords.SequenceEqual(new[] { "清怪", "镇守", "开宝箱" }),
                "remove and save fractional delay");
            Check(await core.ExecuteScriptAsync("$('#cue').value === '测试草稿' && $('#pause-keyword').value === '开 宝 箱'")
                == "true", "preserve both inputs");

            await Change(core, "$('#pause-keyword').value = '<b>停</b>'; $('#add-keyword').click()");
            for (int i = 0; i < 6; i++)
                await Change(core, "$('#pause-keyword').value = '守'.repeat(31) + '" + i + "'; $('#add-keyword').click()");
            Check(await core.ExecuteScriptAsync(@"
                document.querySelectorAll('.pause-tag').length === 10 && !$('.pause-tag b') &&
                $('#add-keyword').disabled && $('#pause-keyword').disabled &&
                $('#page').scrollWidth === $('#page').clientWidth &&
                $('.pause-editor').scrollWidth === $('.pause-editor').clientWidth"
            ) == "true", "ten keywords, escaped text and long tags");
            await Change(core, "$('#reset-keywords').click()");
            saved = new Store(root).Data.prefs;
            Check(saved.pauseKeywords.SequenceEqual(Preferences.DefaultPauseKeywords) && saved.pauseDelay == 1.5,
                "restore keywords only");
            await Change(core, delay + ".value = 0; " + commit);
            await core.ExecuteScriptAsync("delete window.beforeCueEdit; $('[data-value=visual]').click()");
            Console.WriteLine("PASS pause keywords, delay, reset and layout");
        }
    }
}
