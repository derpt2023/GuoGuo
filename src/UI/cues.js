'use strict';

const cuePanel = (() => {
  const limit = 10;
  const normalize = (text) => text.replace(/[\s\p{Cf}]/gu, '').toLowerCase();

  function html() {
    return block(
      '清怪暂停',
      option('autoPause', '自动暂停攻略',
        '字幕出现任一关键词时暂停，按 <kbd>' + keyLabel('toggle') + '</kbd> 继续播放。') +
      '<div class="row"><div class="grow">' +
        '<div class="actions"><h3>触发关键词</h3><span id="pause-count"></span>' +
          '<button class="text" id="reset-keywords">恢复默认关键词</button></div>' +
        '<div class="actions pause-entry"><div class="pause-editor">' +
          '<div id="pause-tags"></div>' +
          '<input id="pause-keyword" maxlength="32" aria-label="新关键词" autocomplete="off"></div>' +
          '<button class="secondary" id="add-keyword">添加</button></div>' +
        '<p id="pause-hint"></p></div></div>' +
      row('暂停延迟', '从首次匹配时开始计时，可设 0 到 60 秒。设为 0 立即暂停。',
        '<label class="controls"><input class="field short" type="number" aria-label="暂停延迟（秒）" ' +
          'data-field="pauseDelay" min="0" max="60" step="0.1">秒</label>') +
      '<div class="cue-options">' +
        option('fade', '暂停时半透明', '继续播放时恢复浮窗不透明度。') +
        option('ocr', '读取画面内嵌字幕', '使用 Windows 中文 OCR 识别字幕。') +
      '</div>' +
      row('本地字幕', '播放视频后可加载与时间轴对应的字幕文件。', btn('subtitles', '导入字幕', 'file')) +
      '<div class="meta" id="caption"></div>'
    ) +
    block('测试字幕规则',
      '<div class="row"><input class="field chatbox" id="cue" maxlength="120" aria-label="测试字幕">' +
        btn('cue', '测试', '', 'primary') + '</div>',
      '<span class="sub" id="cue-tip"></span>');
  }

  // Keep the inputs mounted through preference acknowledgements. Replacing
  // them can interrupt Chinese composition or discard a test caption.
  function sync() {
    for (const button of document.querySelectorAll('#page [data-toggle]')) {
      const key = button.dataset.toggle;
      button.disabled = key === 'fade' && !prefs.autoPause;
      button.setAttribute('aria-checked', !button.disabled && prefs[key]);
    }
    const delay = $('[data-field="pauseDelay"]');
    if (delay !== document.activeElement) delay.value = prefs.pauseDelay;
    const words = prefs.pauseKeywords;
    const tags = $('#pause-tags');
    const key = JSON.stringify(words);
    if (tags.dataset.words !== key) {
      tags.dataset.words = key;
      tags.innerHTML = words.map((word, index) =>
        '<span class="pause-tag">' + esc(word) +
        '<button data-index="' + index + '" aria-label="移除关键词 ' + esc(word) + '" title="移除">' +
        icon('close', 14) + '</button></span>'
      ).join('');
    }
    const full = words.length >= limit;
    $('#pause-count').textContent = words.length + ' / ' + limit;
    $('#pause-keyword').disabled = $('#add-keyword').disabled = full;
    $('#pause-keyword').placeholder = full ? '已达上限，移除后可添加' : '输入关键词，按回车添加';
    $('#pause-hint').textContent = words.length
      ? '保留「暂停」也会匹配「停一下」，保留「清怪」也会匹配「打怪」等提示。'
      : '还没有触发关键词。添加关键词或恢复默认后，才能自动暂停。';
    $('#cue').placeholder = words.length ? '输入一句含「' + words[0] + '」的字幕试试' : '输入一句攻略字幕';
    $('#cue-tip').textContent = !prefs.autoPause ? '请先开启「自动暂停攻略」' :
      !words.length ? '请先添加关键词' : '测试会按当前设置控制正在播放的视频';
    $('[data-act="cue"]').disabled = !prefs.autoPause || !words.length;
  }

  function mount() {
    const input = $('#pause-keyword');
    if (!input) return;
    function add() {
      const word = input.value.trim();
      const key = normalize(word);
      input.focus();
      if (!key) return toast('请输入关键词');
      if (prefs.pauseKeywords.some((w) => normalize(w) === key)) {
        input.select();
        return toast('已添加过这个关键词');
      }
      if (prefs.pauseKeywords.length >= limit) return;
      prefs.pauseKeywords.push(word);
      input.value = '';
      save();
    }
    $('#add-keyword').onclick = add;
    input.onkeydown = (e) => {
      if (e.key === 'Enter' && !e.isComposing && e.keyCode !== 229) {
        e.preventDefault();
        add();
      }
    };
    $('#pause-tags').onclick = (e) => {
      const remove = e.target.closest('button');
      if (!remove) return;
      prefs.pauseKeywords.splice(Number(remove.dataset.index), 1);
      save();
    };
    $('#reset-keywords').onclick = () => {
      prefs.pauseKeywords = [...data.defaultPauseKeywords];
      save();
    };
    const delay = $('[data-field="pauseDelay"]');
    delay.onchange = () => {
      const value = delay.valueAsNumber;
      if (!Number.isFinite(value) || value < 0 || value > 60) {
        delay.value = prefs.pauseDelay;
        toast('请输入 0 到 60 之间的秒数');
      } else delay.value = Math.round(value * 10) / 10;
    };
    sync();
  }

  return { html, mount, sync };
})();
