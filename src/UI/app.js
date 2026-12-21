'use strict';
const $ = (s) => document.querySelector(s);
const esc = (value) =>
  String(value ?? '').replace(
    /[&<>"']/g,
    (x) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[x]
  );
const send = (action, value = '') => window.chrome.webview.postMessage({ action, value });
const pages = {
  home: '跑图首页',
  library: '攻略库',
  tools: '跑图辅助',
  keys: '快捷键',
  settings: '偏好设置',
  help: '使用指南',
};
const features = {
  direction: ['方向提醒', '跟随视频箭头朝向'],
  radar: ['主播雷达', '查看方位与距离'],
  immersive: ['沉浸模式', '淡化浮窗并穿透鼠标'],
  autoPause: ['清怪暂停', '识别清怪或暂停提示'],
  danmaku: ['弹幕投射', '跟随浮窗弹幕开关'],
  dialog: ['自动对话', '允许快捷键启用'],
};
const keyNames = {
  toggle: '播放 / 暂停',
  back: '快退',
  forward: '快进',
  speed: '切换倍速',
  chatToggle: '小窗弹幕',
  visibility: '显示 / 隐藏',
  immersive: '沉浸模式',
  dialog: '自动对话',
  mute: '静音',
  stop: '紧急停止',
};
const navButton = (id) => '<button class="nav" data-page="' + id + '">' + icon(id) + pages[id] + '</button>';
$('#nav').innerHTML =
  ['home', 'library'].map(navButton).join('') +
  '<div class="sep"></div>' +
  ['tools', 'keys'].map(navButton).join('');
$('#footnav').innerHTML = ['settings', 'help'].map(navButton).join('');
$('#windows').innerHTML = ['min', 'max', 'close']
  .map(
    (a, i) =>
      '<button title="' +
      ['最小化', '最大化 / 还原', '退出锅锅'][i] +
      '" data-act="' +
      a +
      '">' +
      icon(a, 16) +
      '</button>'
  )
  .join('');
let page = 'home',
  tab = 'history',
  group = 'visual',
  draft = '',
  data,
  live = {},
  prefs,
  toastTimer;
function toast(msg) {
  $('#toast').textContent = msg;
  $('#toast').classList.add('visible');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $('#toast').classList.remove('visible'), 4000);
}
const btn = (a, label, logo = '', cls = 'secondary', value = '') =>
  `<button class="${cls}" data-act="${a}" data-value="${esc(value)}">${logo ? icon(logo, 16) : ''}${label}</button>`;
const login = () =>
  btn(
    'login',
    '<svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-width="2.1">' +
      '<rect x="2" y="6.5" width="20" height="15" rx="4"/><path d="M6 2.5l4 4m8-4-4 4m-6 6v3m8-3v3"/></svg>登录 B 站',
    '',
    'bili-login'
  );
const mini = (a, title, logo, value = '', cls = '') =>
  `<button class="mini ${cls}" title="${esc(title)}" aria-label="${esc(title)}" data-act="${a}" data-value="${esc(value)}">${icon(logo, 19)}</button>`;
const header = (title, more = '') => `<div class="section-head"><h2>${title}</h2>${more}</div>`;
const block = (title, body, more = '') => `<div>${header(title, more)}<div class="card">${body}</div></div>`;
const row = (title, desc, controls = '') =>
  `<div class="row"><div class="grow"><h3>${title}</h3>${desc ? '<p>' + desc + '</p>' : ''}</div>${controls}</div>`;
const sw = (name, label, disabled) =>
  `<button class="mini" role="switch" aria-label="${label}" aria-checked="${!disabled && !!prefs[name]}" data-toggle="${name}" ${disabled ? 'disabled' : ''}><span class="switch"></span></button>`;
const option = (name, title, desc = '', disabled = false) => row(title, desc, sw(name, title, disabled));
const rangeLabel = (name, value, suffix) =>
  name === 'cacheSeconds' && Number(value) === 0 ? '关闭' : value + suffix;
const slider = (name, title, min, max, suffix, desc = '', step = 1) =>
  row(
    title,
    desc,
    `<input type="range" aria-label="${title}" min="${min}" max="${max}" step="${step}" data-field="${name}" value="${prefs[name]}"><output data-unit="${suffix}">${rangeLabel(name, prefs[name], suffix)}</output>`
  );
const tabs = (list, current) =>
  '<div class="tabs">' +
  Object.entries(list)
    .map(([id, label]) => btn('tab', label, '', current === id ? 'active' : '', id))
    .join('') +
  '</div>';
const keyLabel = (name) => esc((prefs.keys[name] || '未绑定').split(/[,，]/)[0]);
function clock(seconds) {
  const t = Math.floor(seconds || 0),
    two = (x) => ('0' + x).slice(-2);
  return (t >= 3600 ? Math.floor(t / 3600) + ':' : '') + two(Math.floor((t % 3600) / 60)) + ':' + two(t % 60);
}
function record(item, home = false) {
  const playing = item.source === data.playing;
  const type = /^https?:\/\//i.test(item.source) ? '在线' : '本地';
  const part = type === '在线' && item.source.match(/[?&]p=(\d+)(?:[&#]|$)/);
  const time = playing ? '<span id="clock">' + clock(item.seconds) + '</span>' : clock(item.seconds);
  return `<div class="row"><div class="badge">${icon(playing ? 'video' : 'history', 23)}</div>
 <div class="grow"><button class="ell" title="${esc(item.source)}" data-act="open" data-value="${esc(item.source)}"><b${playing ? ' id="playing-title"' : ''}>${esc(item.title || item.source)}</b></button>
 <p>${home ? '' : type + ' · '}${part ? 'P' + part[1] + ' · ' : ''}${playing ? '当前视频 · ' : esc(item.date) + ' · '}${time}</p></div>
 ${mini('favorite', item.favorite ? '取消收藏' : '收藏攻略', 'star', item.source, item.favorite ? 'star on' : 'star')}
 ${playing ? mini('command', '快退', 'back', 'back') + mini('command', '播放 / 暂停', 'autoPause', 'toggle') + mini('command', '快进', 'forward', 'forward') + btn('focus', '显示浮窗', 'eye') : btn('open', '继续播放', 'play', 'secondary', item.source)}
 ${home ? '' : mini('remove', '移除记录', 'close', item.source)}</div>`;
}
function home() {
  const hero = `<div class="hero"><div>
  <h2>今天去哪儿跑图？</h2>
  <p>打开攻略视频，边看边探索提瓦特。</p>
  <form class="source" id="source">${icon('link', 18)}
  <input id="url" aria-label="攻略视频地址" autocomplete="off" value="${esc(draft)}" placeholder="粘贴 B 站链接、BV 号或直播间地址">
  <button class="primary">${icon('play', 15)}开始跑图</button></form>
  <div class="actions">${btn('local', '本地视频', 'file', 'text')}${btn('subtitles', '导入字幕', 'clipboard', 'text')}${data.gamePath ? btn('startGame', '启动原神', 'play', 'text') : ''}</div>
 </div></div>`;
  const tiles = Object.entries(features)
    .map(
      ([
        id,
        [label, desc],
      ]) => `<button class="tile" data-toggle="${id}" role="switch" aria-checked="${!!prefs[id]}">
 <div class="badge ${id}">${icon(id, 23)}</div><div><h3>${label}</h3><p>${id === 'dialog' && prefs.dialog ? '在游戏按 ' + keyLabel('dialog') + ' 启动' : desc}</p></div>
 <span class="switch"></span></button>`
    )
    .join('');
  let last = data.items[0];
  return (
    hero +
    '<div>' +
    header('常用功能', btn('page', '全部设置 ' + icon('next', 14), '', 'text', 'tools')) +
    '<div class="tiles">' +
    tiles +
    '</div></div>' +
    (last
      ? block(
          '最近播放',
          record(last, true),
          btn('page', '攻略库 ' + icon('next', 14), '', 'text', 'library')
        )
      : block(
          '快捷操作',
          `<div class="row quick">${['toggle', 'back', 'forward', 'speed', 'visibility', 'immersive'].map((k) => '<span><kbd>' + keyLabel(k) + '</kbd>' + keyNames[k] + '</span>').join('')}</div>`,
          btn('page', '自定义快捷键 ' + icon('next', 14), '', 'text', 'keys')
        ))
  );
}
function library() {
  const filtered = data.items.filter((r) => tab === 'history' || r.favorite);
  return (
    tabs({ history: '播放历史', saved: '我的收藏' }, tab) +
    (filtered.length
      ? '<div class="card">' +
        filtered.map((r) => record(r)).join('') +
        '</div>' +
        (tab === 'history'
          ? '<div class="actions">' + btn('clear', '清除未收藏的记录', '', 'ghost') + '</div>'
          : '')
      : '<div class="card empty">' +
        icon(tab === 'history' ? 'history' : 'star', 36) +
        '<p>' +
        (tab === 'history' ? '还没有播放记录' : '播放攻略后，点星标即可收藏') +
        '</p>' +
        btn('page', '去打开攻略', 'play', 'primary', 'home') +
        '</div>')
  );
}
function mapRegion(which, title, presets) {
  return row(
    title,
    '<span class="map-presets">' + presets + '</span>',
    Object.keys({ x: 1, y: 1, size: 1 })
      .map(
        (k, i) =>
          '<label class="controls">' +
          ['X', 'Y', '直径'][i] +
          '<input class="field short" type="number" step=".01" ' +
          (k === 'size' ? 'min="4" max="65"' : 'min="0" max="100"') +
          ' value="' +
          prefs[which][k] +
          '" data-field="' +
          which +
          '.' +
          k +
          '"></label>'
      )
      .join('')
  );
}
function mapLibrary() {
  const { folder, version, installed, busy, percent, message } = data.maps;
  const folderLabel = folder === data.root + '\\Maps' ? '数据目录下的 Maps 文件夹' : folder;
  const picker = btn('autoMap', '自动检测', '', 'ghost') + btn('pickMap', '选择全图', 'file');
  const download = btn('downloadMap', installed ? '校验并修复' : '下载地图', 'download', 'primary');
  const note = busy
    ? '<span class="map-progress"><progress max="100" value="' + percent +
      '" aria-label="地图进度"></progress><span>' + percent + '%</span></span>'
    : '';
  return block(
    '定位地图',
    row(
      '提瓦特全图',
      data.mapPath ? '<span class="sub">' + esc(data.mapPath) + '</span>' : '下载后可离线定位，无需安装 BetterGI。',
      busy ? '' : picker
    ) +
    row(
      'BetterGI 地图资源 · ' + esc(version),
      '全图、城镇和地下图层，安装后约 45 MB。来源为 GitHub 和 NuGet。' + note,
      busy ? btn('cancelMap', '取消') : btn('importMap', '导入离线包', '', 'ghost') + download
    ) +
    '<div class="meta map-folder"><span title="' + esc(folder) + '">下载位置　' + esc(folderLabel) + '</span>' +
      (busy ? '' : btn('mapFolder', '更改位置', '', 'text')) +
      (message ? '<div role="status">' + esc(message) + '</div>' : '') + '</div>'
  );
}
function tools() {
  const top = tabs(
    { visual: '方向与雷达', window: '悬浮窗', captions: '清怪暂停', chat: '弹幕投射', talk: '自动对话' },
    group
  );
  if (group === 'visual')
    return (
      top +
      block(
        '小地图导航',
        option('direction', '方向提醒', '读取视频左上角的箭头，用 30° 弧光在游戏小地图上标出朝向。') +
          option('radar', '主播雷达', '在提瓦特全图中定位双方，用徽章提示主播方位和估算距离。') +
          '<div class="meta" id="vision"></div>',
        btn('preview', '投影预览', 'eye')
      ) +
      badgePanel.html() +
      mapLibrary() +
      block(
        '小地图校准',
        mapRegion(
          'gameMap',
          '游戏小地图',
          btn('resetMaps', '键鼠布局', '', 'text') + btn('controllerMaps', '手柄布局', '', 'text')
        ) +
          mapRegion(
            'videoMap',
            '视频小地图',
            btn('calibrate', '画面校准', 'radar', 'text') + btn('resetVideo', '重置视频区域', '', 'text')
          ) +
          '<div class="meta">建议游戏分辨率为 1920 × 1080，两侧小地图固定北向。以左上角为原点，圆心 X 按宽度百分比填写，Y 和直径按高度百分比填写。</div>'
      ) +
      '<div id="calibration"></div>'
    );
  if (group === 'window')
    return (
      top +
      block(
        '悬浮播放',
        option('dock', '固定在左下角', '关闭后可拖动浮窗。建议游戏使用 1920 × 1080 分辨率。') +
          option('pinned', '窗口置顶') +
          slider('opacity', '窗口不透明度', 15, 100, '%') +
          option(
            'immersive',
            '沉浸模式',
            '浮窗不透明度降至原来的 24%，鼠标可穿透。再按 ' + keyLabel('immersive') + ' 恢复。'
          ) +
          option('hole', '光标挖孔', '沉浸模式下，在光标周围留出圆形区域。') +
          option(
            'dodge',
            '跳到对角',
            prefs.dock ? '关闭「固定在左下角」后可用。' : '沉浸模式下，光标进入时将浮窗移到屏幕对角。',
            prefs.dock
          )
      )
    );
  if (group === 'captions')
    return (
      top +
      block(
        '清怪暂停',
        option(
          'autoPause',
          '自动暂停攻略',
          '字幕提示「暂停」「清怪」等操作时立即暂停，按 <kbd>' + keyLabel('toggle') + '</kbd> 继续播放。'
        ) +
          option('fade', '暂停时半透明', '清怪期间降低浮窗不透明度，恢复播放时还原。', !prefs.autoPause) +
          option('ocr', '读取画面内嵌字幕', '使用 Windows 中文 OCR 识别画面下方。可关闭以节省资源。') +
          row('本地字幕', '播放视频后可加载与时间轴对应的字幕文件。', btn('subtitles', '导入字幕', 'file')) +
          '<div class="meta" id="caption"></div>'
      ) +
      block(
        '测试字幕规则',
        row('输入一句攻略字幕', '测试会按当前设置控制正在播放的视频。') +
          '<div class="row"><input class="field chatbox" id="cue" maxlength="120" placeholder="试试「这里先暂停一下，把怪清掉」">' +
          btn('cue', '测试', '', 'primary') +
          '</div>'
      )
    );
  if (group === 'chat')
    return (
      top +
      block(
        '视频与直播弹幕',
        option('danmaku', '弹幕投射', '同时开启 B 站弹幕后，弹幕只在游戏里滚动，从小地图、雷达和浮窗下方穿过。关闭投射可恢复浮窗弹幕。') +
          row(
            '显示区域',
            '',
            '<select data-field="chatArea" aria-label="显示区域">' +
              Object.entries({ top: '屏幕上方', bottom: '屏幕下方', full: '整个屏幕' })
                .map(
                  ([value, label]) =>
                    '<option value="' +
                    value +
                    '" ' +
                    (value === prefs.chatArea ? 'selected' : '') +
                    '>' +
                    label +
                    '</option>'
                )
                .join('') +
              '</select>'
          ) +
          slider('chatOpacity', '不透明度', 10, 100, '%') +
          slider('chatSize', '字号', 14, 54, ' px') +
          slider('chatSpeed', '滚动速度', 50, 360, ' px/s'),
        btn('preview', '投影预览', 'eye')
      )
    );
  return (
    top +
    '<div class="note warn">自动对话会向游戏发送鼠标点击，开启「自动选择普通选项」后还会按 F。误操作可能影响剧情或账号。请确认游戏规则并留意画面。</div>' +
    block(
      '对话辅助',
      option(
        'dialog',
        '允许启用自动对话',
        '在原神或星穹铁道中按 ' + keyLabel('dialog') + ' 启停。普通对白可连续点击，原神黑底旁白出现「点击后继续」时只点一次。切出游戏自动停止。'
      ) +
        option('selectOptions', '自动选择普通选项', '按 F 选择默认选项。选项仍在时每隔至少 400 毫秒重试，消失后停止按键。请保留游戏的 F 键绑定。') +
        '<div class="meta" id="talk"></div>'
    ) +
    '<div class="note">遇到误操作，按 <kbd>' +
    keyLabel('stop') +
    '</kbd> 紧急停止。</div>'
  );
}
function keys() {
  return (
    block(
      '游戏内快捷键',
      row(
        '游戏热键兼容组件',
        data.gameKeys
          ? data.gameDialog
            ? '组件已接管全部游戏内快捷键。更改快捷键绑定后，请重新启用组件。'
            : '旧版组件仅接收部分播放器按键。请使用随锅锅提供的 GuoGuo.Keys.exe。'
          : '若游戏中快捷键或自动对话失效，可仅授权 GuoGuo.Keys.exe。组件接收全部游戏内快捷键。自动对话会点击继续，另开「自动选择普通选项」后才会按 F。',
        btn('gameKeys', data.gameKeys ? '关闭组件' : '启用游戏热键', '', data.gameKeys ? 'ghost' : 'primary')
      ) +
        option('autoGameKeys', '随锅锅启动', '从下次启动锅锅起，自动请求一次管理员授权。取消后仍可使用普通快捷键。')
    ) +
    block(
      '快捷键绑定',
      '<div class="keys-grid">' +
        Object.entries(keyNames)
          .map(
            ([id, label]) =>
              '<label><span>' +
              label +
              '</span><input class="field" data-key="' +
              id +
              '" value="' +
              esc(prefs.keys[id]) +
              '"></label>'
          )
          .join('') +
        '</div><div class="row">' +
        btn('saveKeys', '保存绑定', 'check', 'primary') +
        btn('resetKeys', '恢复默认', '', 'ghost') +
        '</div>'
    ) +
    block(
      '生效范围',
      option('global', '在其他应用中启用', '默认仅在游戏或浮窗处于前台时响应。紧急停止始终可用。')
    ) +
    '<div class="note">小窗弹幕键切换当前 B 站视频或直播的弹幕，不更改投射或默认偏好。多组按键用逗号分隔。支持 Ctrl、Shift、Alt 组合键、鼠标侧键 X1 / X2 及 Pad:LB+A 等 XInput 手柄组合。留空可禁用单项，请保留紧急停止。建议避开游戏常用键。</div>'
  );
}
function updatePanel() {
  const { version, arch, latest, status, busy, canCancel } = data.update;
  const buttons = busy ? (canCancel ? btn('cancelUpdate', '取消') : '') :
    btn('checkUpdate', '检查更新', '', latest ? 'secondary' : 'primary') +
    (latest ? btn('installUpdate', '下载并更新', 'download', 'primary') : '');
  return row('锅锅 v' + esc(version) + ' · ' + esc(arch),
    '<span role="status">' + esc(status || '检查适用于本机的最新版本。') + '</span>', buttons);
}
function showUpdate() {
  const state = data.update;
  $('#version').textContent = 'v' + state.version;
  $('#arch').textContent = state.arch;
  const link = $('[data-page="settings"]');
  link.classList.toggle('has-update', !!state.latest);
  link.title = state.latest ? '可更新至 v' + state.latest : '';
  if ($('#update-panel')) $('#update-panel').innerHTML = updatePanel();
}
function settings() {
  return (
    block('软件更新',
      '<div id="update-panel">' + updatePanel() + '</div>' +
      option('autoUpdate', '启动时自动检查更新', '仅检查 GitHub 正式版。得到你的确认后才会下载安装。'),
      btn('releasePage', '发行说明', '', 'text')) +
    block(
      'B 站播放',
      row('B 站账号', '在官方网页完成登录，攻略浮窗会沿用该登录状态。', login()) +
        option('biliSubtitles', '自动开启中文字幕', '优先简体字幕。部分字幕需要登录后才能使用。') +
        option('biliDanmaku', '默认开启视频弹幕', '打开攻略时开启 B 站弹幕。投射到游戏还需开启「跑图辅助 → 弹幕投射」。') +
        option('highest', '优先最高画质', '根据视频和账号权限，选择可用的最高清晰度。')
    ) +
    block(
      '启动行为',
      option('minimize', '开始跑图后最小化启动器', '悬浮窗会独立保留。') +
        row(
          '原神程序',
          '<span class="sub">' + esc(data.gamePath || '选择游戏程序后，可在首页手动启动原神。') + '</span>',
          (data.gamePath ? btn('startGame', '启动原神', 'play') : '') + btn('gamePath', '选择程序', 'file')
        )
    ) +
    block(
      '本地数据',
      '<div class="row"><div class="grow"><h3>存储位置</h3><div class="sub">' +
        esc(data.root) +
        '</div></div>' +
        btn('folder', '打开目录', 'file') +
        btn('move', '更改位置', '', 'primary') +
        '</div>' +
        slider(
          'cacheSeconds',
          '小地图截图保留时长',
          0,
          120,
          ' 秒',
          '定位时每秒保存游戏和视频的小地图裁剪图至 RadarFrames，过期自动清理。设为 0 可关闭保存。',
          5
        ) +
        '<div class="meta">配置、攻略库和浏览器数据保存在此处。切换后重启生效，旧目录会保留。新目录使用独立的浏览器缓存和登录状态。</div>'
    ) +
    block(
      '关于锅锅',
      row(
        '锅锅 GuoGuo',
        'Windows 桌面跑图助手，视频通过系统 WebView2 播放。',
        btn('page', '使用指南', 'help', 'secondary', 'help')
      )
    )
  );
}
function help() {
  return (
    '<div id="guide" class="card">' +
    row(
      '1　打开攻略',
      '首页可先登录 B 站，再粘贴视频或直播链接。在线播放不会自动下载视频文件。也可打开本地视频。浮窗默认固定在左下角，想移动时请到「跑图辅助 → 悬浮窗」关闭固定。'
    ) +
    row(
      '2　回到游戏',
      '用窗口化或无边框模式运行原神。按 <kbd>' +
        keyLabel('toggle') +
        '</kbd> 暂停或播放，按 <kbd>' +
        keyLabel('visibility') +
        '</kbd> 显隐浮窗，按 <kbd>' +
        keyLabel('immersive') +
        '</kbd> 进入或退出穿透。切回首页也可直接关闭沉浸模式。'
    ) +
    row(
      '3　校准小地图',
      '在「跑图辅助 → 方向与雷达」下载地图，也可选择已有的 Teyvat_0_256.png。保持两侧小地图北向固定。弧光跟随视频箭头。缺少全图时，雷达只能比对重叠地形。'
    ) +
    row(
      '4　字幕与弹幕',
      '清怪暂停会读取网页字幕、导入的字幕或画面文字。暂停后按 <kbd>' +
        keyLabel('toggle') +
        '</kbd> 继续播放并恢复原不透明度。要在游戏中看到弹幕，请同时打开「跑图辅助 → 弹幕投射」和浮窗内的弹幕开关。'
    ) +
    row(
      '5　停止辅助',
      '按 <kbd>' + keyLabel('stop') + '</kbd> 停止自动对话，暂停播放并退出沉浸。关闭启动器会同时退出浮窗。'
    ) +
    '</div>' +
    '<div class="actions">' +
    btn('page', '去跑图', 'play', 'primary', 'home') +
    btn('preview', '投影预览', 'eye') +
    btn('demo', '打开参考视频', 'video') +
    '</div>'
  );
}
function draw() {
  const scroll = $('#page').scrollTop;
  const activeRange = document.activeElement?.type === 'range' && document.activeElement.dataset.field;
  document.querySelectorAll('.nav').forEach((b) => b.classList.toggle('active', b.dataset.page === page));
  $('h1').textContent = pages[page];
  $('#account').innerHTML = page === 'home' ? login() : '';
  $('#page').innerHTML =
    '<div class="wrap">' + { home, library, tools, keys, settings, help }[page]() + '</div>';
  badgePanel.mount();
  // A saved setting redraws the page. Preserve focus for repeated arrow-key adjustments.
  if (activeRange) $('#page input[data-field="' + CSS.escape(activeRange) + '"]')?.focus({ preventScroll: true });
  $('#page').scrollTop = scroll;
  status();
}
function status() {
  $('#game').classList.toggle('on', !!live.game);
  $('#game span').textContent = live.game ? '游戏已就绪' : '等待游戏';
  for (const key of ['vision', 'caption', 'talk', 'clock'])
    if ($('#' + key))
      $('#' + key).textContent = key === 'clock' ? clock(live.seconds) : live[key] || '等待视频';
}
function save() {
  send('prefs', prefs);
}
function go(id) {
  page = id;
  $('#page').scrollTop = 0;
  draw();
}
function launch() {
  const value = $('#url').value.trim();
  if (!value) {
    toast('请先粘贴视频地址，或选择本地视频');
    $('#url').focus();
    return;
  }
  send('launch', value);
}
document.addEventListener('submit', (e) => {
  e.preventDefault();
  launch();
});
document.addEventListener('input', (e) => {
  const el = e.target;
  if (el.id === 'url') draft = el.value;
  if (el.type === 'range') {
    const output = el.nextElementSibling;
    output.textContent = rangeLabel(el.dataset.field, el.value, output.dataset.unit);
  }
});
document.addEventListener('change', (e) => {
  const el = e.target;
  if (el.dataset.field) {
    const [name, sub] = el.dataset.field.split('.');
    if (sub) prefs[name][sub] = Number(el.value);
    else prefs[name] = el.tagName === 'SELECT' ? el.value : Number(el.value);
    save();
  }
});
document.addEventListener('click', (e) => {
  const b = e.target.closest('button');
  if (!b) return;
  const { page: next, toggle, act, value } = b.dataset;
  if (next) return go(next);
  if (toggle) {
    if (!prefs[toggle] && (toggle === 'dialog' || toggle === 'selectOptions')) return send('consent', toggle);
    prefs[toggle] = !prefs[toggle];
    save();
    return;
  }
  if (!act) return;
  if (act === 'resetVideo') {
    prefs.videoMap = { x: 8.75, y: 11.57, size: 19.8 };
    save();
    return;
  }
  if (act === 'page') return go(value);
  if (act === 'tab') {
    if (page === 'library') tab = value;
    else group = value;
    draw();
    return;
  }
  if (act === 'saveKeys') {
    const keys = Object.fromEntries(
      [...document.querySelectorAll('[data-key]')].map((x) => [x.dataset.key, x.value.trim()])
    );
    send('keys', keys);
    return;
  }
  if (act === 'cue') return send(act, $('#cue').value);
  send(act, value);
});
document.addEventListener('mousedown', (e) => {
  if (e.button === 0 && e.target.closest('.drag') && !e.target.closest('button')) send('drag');
});
document.addEventListener('dblclick', (e) => {
  if (e.target.closest('.drag') && !e.target.closest('button')) send('max');
});
function calibrate(uri) {
  const host = $('#calibration');
  if (!host) return;
  host.innerHTML = '<div class="note">在画面中按住小地图中心，拖到圆周后松开即可保存。</div><canvas></canvas>';
  const c = host.querySelector('canvas'),
    g = c.getContext('2d'),
    img = new Image();
  let active = false,
    x,
    y,
    r;
  const point = (e) => [(e.offsetX * c.width) / c.clientWidth, (e.offsetY * c.height) / c.clientHeight];
  function paint() {
    g.drawImage(img, 0, 0);
    g.beginPath();
    g.arc(x, y, r, 0, 2 * Math.PI);
    g.strokeStyle = '#18ffbe';
    g.lineWidth = 3;
    g.stroke();
  }
  img.onload = () => {
    c.width = img.width;
    c.height = img.height;
    x = (c.width * prefs.videoMap.x) / 100;
    y = (c.height * prefs.videoMap.y) / 100;
    r = (c.height * prefs.videoMap.size) / 200;
    paint();
    c.scrollIntoView({ block: 'center' });
  };
  img.src = uri;
  c.onpointerdown = (e) => {
    c.setPointerCapture(e.pointerId);
    active = true;
    [x, y] = point(e);
    r = 1;
    paint();
  };
  c.onpointermove = (e) => {
    if (active) {
      const [a, b] = point(e);
      r = Math.hypot(x - a, y - b);
      paint();
    }
  };
  c.onpointerup = () => {
    active = false;
    if (r > 3) {
      prefs.videoMap = {
        x: +((100 * x) / c.width).toFixed(2),
        y: +((100 * y) / c.height).toFixed(2),
        size: +((200 * r) / c.height).toFixed(2),
      };
      save();
      toast('已更新视频小地图区域');
    }
  };
}
window.chrome.webview.addEventListener('message', ({ data: msg }) => {
  if (msg.type === 'toast') toast(msg.text);
  if (msg.type === 'state') {
    data = msg;
    prefs = data.prefs;
    if (msg.clear) draft = '';
    draw();
    showUpdate();
  }
  if (msg.type === 'softwareUpdate' && data) {
    data.update = msg.update;
    showUpdate();
  }
  if (msg.type === 'live') {
    live = msg;
    status();
  }
  if (msg.type === 'mapProgress' && data?.maps?.busy) {
    data.maps.percent = msg.value;
    const bar = $('.map-progress progress');
    if (bar) {
      bar.value = msg.value;
      bar.nextElementSibling.textContent = msg.value + '%';
    }
  }
  if (msg.type === 'title' && data.playing === msg.source && data.items.length) {
    data.items[0].title = msg.title;
    if ($('#playing-title')) $('#playing-title').textContent = msg.title;
  }
  if (msg.type === 'frame') calibrate(msg.uri);
});
send('ready');
