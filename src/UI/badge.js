'use strict';

// Keep one pair of native renders per avatar. Opacity changes stay local
// during a drag and use the usual preferences bridge when it ends.
const badgePanel = (() => {
  let samples;
  const fields = { badgeOpacity: 'normal', nearBadgeOpacity: 'near' };

  function html() {
    return block(
      '主播徽章',
      '<div class="badge-settings"><div class="badge-sliders">' +
        slider('badgeOpacity', '常规不透明度', 0, 100, '%') +
        slider('nearBadgeOpacity', '近距离不透明度', 0, 100, '%') +
        '<p>约 23 米内切换到近距离。距离显示为 0 或 1 米时隐藏徽章。</p></div>' +
        '<div class="badge-scene" aria-label="主播徽章预览">' +
          '<div>常规<img data-sample="normal" alt="常规徽章预览"></div>' +
          '<div>近距离<img data-sample="near" alt="近距离徽章预览"></div>' +
        '</div></div>' +
        row(
          '自动使用 UP 主头像',
          data.hasAvatar ? '本地视频或无法读取时显示备用头像。' : '可为本地视频或无法读取头像的攻略选择备用图片。',
          btn('avatar', '备用图片', 'file') +
            (data.hasAvatar ? btn('restoreAvatar', '清除备用', '', 'ghost') : '')
        ),
      '<div class="actions">' + btn('resetBadge', '恢复默认', '', 'text') +
        btn('preview', '近距离投影', 'eye', 'secondary', 'near') + '</div>'
    );
  }

  function mount() {
    const panel = $('.badge-settings');
    if (!panel) return;
    if (!samples) send('badgeSamples');
    for (const [key, name] of Object.entries(fields)) {
      const slider = panel.querySelector('[data-field="' + key + '"]');
      const image = panel.querySelector('[data-sample="' + name + '"]');
      if (samples) image.src = samples[name];
      slider.oninput = () => { image.style.opacity = slider.value / 100; };
      slider.oninput();
    }
  }

  window.chrome.webview.addEventListener('message', ({ data: msg }) => {
    if (msg.type === 'badgeChanged') samples = null;
    else if (msg.type === 'badgeSamples') samples = msg;
    else return;
    mount();
  });
  return { html, mount };
})();
