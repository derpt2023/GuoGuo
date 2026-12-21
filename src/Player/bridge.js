(() => {
  if (top !== window) return;
  const bridge = window.chrome.webview;
  const send = (payload) => bridge.postMessage(payload);
  const trim = (x) =>
    String(x || '')
      .replace(/\s+/g, ' ')
      .trim()
      .slice(0, 250);
  const live = location.hostname === 'live.bilibili.com';
  const local = location.protocol === 'file:';
  let mode = 'focus',
    resume = 0,
    started = false,
    video = null,
    fitted = null;
  let style,
    lastStatus = '';
  const player =
    '.bpx-player-video-area, .bpx-player-container, .bilibili-player, .live-player-mounter, .bilibili-live-player-video-area, #live-player, #bilibili-player';
  const captions =
    '.bili-subtitle-x-subtitle-panel-major-group,.bili-subtitle-x-subtitle-panel-minor-group,.bpx-player-subtitle-panel-text,.subtitle-item-text';
  const styles = [
    'html[data-gg],html[data-gg] body{margin:0!important;overflow:hidden!important;background:#000!important}',
    '[data-gg-parent]{transform:none!important;filter:none!important;contain:none!important;overflow:visible!important;perspective:none!important;clip-path:none!important}',
    'html[data-gg=focus] [data-gg-parent]>:not([data-gg-parent],[data-gg-fit]){visibility:hidden!important;pointer-events:none!important}',
    '[data-gg-fit]{position:fixed!important;inset:0!important;width:100vw!important;height:100vh!important;min-width:0!important;min-height:0!important;max-width:none!important;max-height:none!important;z-index:2147483647!important;margin:0!important;transform:none!important;background:#000!important;object-fit:contain!important}',
    '[data-gg-fit] video{object-fit:contain!important}',
    'html[data-gg=immersive] *{visibility:hidden!important}',
    'html[data-gg=immersive] video[data-gg-fit]{visibility:visible!important;pointer-events:none!important}',
    'html[data-gg=immersive] video::-webkit-media-controls{display:none!important}',
  ].join('\n');

  function fit() {
    const target =
      !video || mode === 'page' ? null : mode === 'immersive' ? video : video.closest(player) || video;
    if (target === fitted && (!target || document.documentElement.dataset.gg === mode)) return;
    document.querySelectorAll('[data-gg-parent],[data-gg-fit]').forEach((node) => {
      node.removeAttribute('data-gg-parent');
      node.removeAttribute('data-gg-fit');
    });
    fitted = target;
    delete document.documentElement.dataset.gg;
    if (target) {
      if (!style || !style.isConnected) {
        style = document.createElement('style');
        style.textContent = styles;
        document.documentElement.append(style);
      }
      document.documentElement.dataset.gg = mode;
      for (let parent = target.parentElement; parent; parent = parent.parentElement)
        parent.setAttribute('data-gg-parent', '');
      target.setAttribute('data-gg-fit', '');
    }
    if (video && (local || !video.closest(player))) video.controls = mode !== 'immersive';
    window.dispatchEvent(new Event('resize'));
  }

  function detect() {
    const all = [...document.querySelectorAll('video')];
    const score = (v) => (v.paused ? 0 : 1e7) + (v.closest(player) ? 1e6 : 0) + v.clientWidth * v.clientHeight;
    video = all.sort((a, b) => score(b) - score(a))[0] || null;
    fit();
  }

  // Deliberately use only the video pixels (no controls, captions or danmaku).
  // A tainted canvas or protected player falls back to WebView2's preview.
  const frames = new Map();
  let blockedUntil = 0;
  window.__guoguoVideoFrame = (cornerOnly = false) => {
    if (!video?.isConnected || video.readyState < 2 || performance.now() < blockedUntil) return null;
    const { videoWidth: w, videoHeight: h } = video;
    if (w < 32 || h < 32) return null;
    try {
      const k = Math.min(1, 1920 / w, 1080 / h);
      // Guides often magnify the minimap and crop away its rim.
      // Preserve the height for the HUD coordinate system in Frames.Locate.
      const height = Math.round(h * k);
      const width = Math.min(Math.round(w * k), cornerOnly ? Math.ceil(.67 * height) : Infinity);
      const rows = cornerOnly ? Math.min(height, Math.ceil(.67 * height)) : height;
      let frame = frames.get(cornerOnly);
      if (!frame || frame.width !== width || frame.height !== height) {
        frame = document.createElement('canvas');
        frame.width = width;
        frame.height = height;
        frames.set(cornerOnly, frame);
      }
      frame.getContext('2d', { alpha: false }).drawImage(video,
        0, 0, Math.min(w, width / k), Math.min(h, rows / k), 0, 0, width, rows);
      const result = frame.toDataURL('image/jpeg', .92);
      if (!result.startsWith('data:image/jpeg;base64,') || result.length > 4194327) return null;
      return result.slice(23);
    } catch {
      frames.clear();
      blockedUntil = performance.now() + 5000;
      return null;
    }
  };

  // Select only choices that the site presents as available to this viewer.
  // Stop applying preferences after startup so manual changes stay in effect.
  let preferences, pending, preferenceTimer, mediaAddress;
  function currentPart() {
    const query = new URLSearchParams(location.search);
    return location.pathname + ':' + (query.get('p') || '1') + ':' + (query.get('cid') || '');
  }

  function configurePlayback(danmaku, highest, subtitles) {
    const address = currentPart();
    const fresh = mediaAddress !== address || !preferences;
    mediaAddress = address;
    pending = {
      dm: fresh || preferences.danmaku !== danmaku || pending.dm,
      quality: highest && (fresh || !preferences.highest || pending.quality),
      subtitles: !live && subtitles && (fresh || !preferences.subtitles || pending.subtitles),
      tries: 0,
    };
    preferences = { danmaku, highest, subtitles };
    clearInterval(preferenceTimer);
    preferenceTimer = setInterval(() => {
      if (++pending.tries > 32 || (!pending.dm && !pending.quality && !pending.subtitles)) {
        pending.dm = pending.quality = pending.subtitles = false;
        clearInterval(preferenceTimer);
        return;
      }
      if (!video?.isConnected || !video.videoWidth) return;
      if (live) applyLivePreferences();
      else applyVideoPreferences();
    }, 500);
  }

  // A user choosing a track or using the switch while controls load wins.
  document.addEventListener('click', (event) => {
    if (!event.isTrusted || !pending || !event.target.closest) return;
    if (event.target.closest('.bpx-player-ctrl-subtitle')) pending.subtitles = false;
    if (event.target.closest('.bpx-player-dm-switch')) pending.dm = false;
    if (event.target.closest('.bpx-player-ctrl-quality')) pending.quality = false;
  }, true);

  function unlocked(item) {
    return !item.matches('[disabled],[aria-disabled="true"],.disabled,.bpx-state-disabled') &&
      !item.querySelector('[class*="badge-needlogin"],[class*="badge-bigvip"],[class*="badge-pay"]') &&
      !/登录|会员|付费|购买|试用|专享|解锁/.test(item.textContent);
  }

  function subtitleRank(code, name) {
    code = (code || '').toLowerCase().replaceAll('_', '-');
    const ai = /^ai-|^auto-/.test(code) || /AI|自动生成/.test(name);
    const language = code.replace(/^(ai|auto)-/, '');
    if (/^zh-(cn|hans|sg)(-|$)/.test(language) || /简体|簡體|中文（中国）/.test(name)) return ai ? 2 : 0;
    if (/^zh-(hant|tw|hk|mo)/.test(language) || /繁体|繁體/.test(name)) return ai ? 4 : 3;
    if (/^(zh|cmn|zho)(-|$)/.test(language) || /中文|汉语|普通话/.test(name)) return ai ? 2 : 1;
    return 5;
  }

  function applySubtitles(box) {
    const menu = box.querySelector('.bpx-player-ctrl-subtitle');
    if (!menu) return;
    const languages = menu.querySelector('.bpx-player-ctrl-subtitle-language');
    const login = menu.querySelector('.bpx-player-ctrl-subtitle-language-unlogin');
    // The public player may populate hidden rows behind a login prompt.
    if (login && getComputedStyle(login).display !== 'none') return;
    if (languages && getComputedStyle(languages).display === 'none') return;
    const primary = menu.querySelector('.bpx-player-ctrl-subtitle-major-inner') || languages || menu;
    const rows = [...primary.querySelectorAll('.bpx-player-ctrl-subtitle-language-item[data-lan]')]
      .filter((row) => !row.closest('.bpx-player-ctrl-subtitle-minor') && unlocked(row) &&
        !row.hidden && getComputedStyle(row).display !== 'none' &&
        !/^(off|close|none|0|)$/.test(row.dataset.lan) && trim(row.textContent) !== '关闭');
    if (!rows.length) return;
    const rank = (row) => subtitleRank(row.dataset.lan, trim(row.textContent));
    const best = rows.sort((a, b) => rank(a) - rank(b))[0];
    const selected = rows.find((row) => row.matches('.bpx-state-active,.active,[aria-selected="true"]'));
    pending.subtitles = false;
    if (!selected || rank(best) < rank(selected)) best.click();
  }

  function applyVideoPreferences() {
    const box = video.closest('.bpx-player-container, .bilibili-player') || document;
    const dm = box.querySelector('.bpx-player-dm-switch input[type=checkbox], .bui-danmaku-switch-input');
    if (pending.dm && dm && !dm.disabled) {
      pending.dm = false;
      if (dm.checked !== preferences.danmaku) dm.click();
    }
    if (pending.subtitles) applySubtitles(box);
    if (pending.quality) {
      const menu = box.querySelectorAll('.bpx-player-ctrl-quality-menu-item[data-value]');
      // Bilibili orders this menu from the highest stream down to Auto (0).
      const best = [...menu].find((item) => +item.dataset.value > 0 && unlocked(item));
      if (!best) return;
      pending.quality = false;
      if (!best.classList.contains('bpx-state-active')) best.click();
    }
  }

  function applyLivePreferences() {
    // Live mounts controls and text labels on hover. Never guess icon order.
    const show = (el, type) => el?.dispatchEvent(new MouseEvent(type, { bubbles: true }));
    show(video, 'mousemove');
    const controls = video.closest('.live-player-mounter')?.querySelector('.live-web-player-controller');
    if (!controls) return;
    if (pending.dm) {
      const toggles = controls.querySelectorAll('.right-area .tip-wrap');
      for (const node of toggles) show(node, 'mouseenter');
      const control = [...toggles].find((node) => /^(开启|打开|关闭)弹幕$/.test(trim(node.querySelector('.tip')?.textContent)));
      if (control) {
        const enabled = trim(control.querySelector('.tip').textContent) === '关闭弹幕';
        if (enabled !== preferences.danmaku) control.querySelector('.icon')?.click();
        pending.dm = false;
        for (const node of toggles) show(node, 'mouseleave');
      }
    }
    if (pending.quality) {
      const menu = controls.querySelector('.quality-wrap');
      show(menu, 'mouseenter');
      const best = [...controls.querySelectorAll('.quality-wrap .list-it')].find((item) =>
        !item.textContent.includes('自动') && unlocked(item));
      if (!best) return;
      if (!best.classList.contains('selected')) best.click();
      pending.quality = false;
      show(menu, 'mouseleave');
    }
  }

  function activeText() {
    for (const track of video.textTracks) {
      if (track.mode === 'showing' && track.activeCues?.length) {
        const text = Array.from(track.activeCues, (x) => x.text).join(' ');
        if (text) return trim(text);
      }
    }
    for (const el of document.querySelectorAll(captions)) {
      const line = trim(el.textContent);
      if (line) return line;
    }
    return '';
  }

  // Report the actual image area, excluding CSS letterboxing, in viewport coordinates.
  function viewport(v) {
    if (!v || !v.videoWidth || !v.videoHeight || !innerWidth || !innerHeight) return null;
    const b = v.getBoundingClientRect();
    const k = Math.min(b.width / v.videoWidth, b.height / v.videoHeight);
    const w = v.videoWidth * k,
      h = v.videoHeight * k;
    return [
      (b.left + (b.width - w) / 2) / innerWidth,
      (b.top + (b.height - h) / 2) / innerHeight,
      w / innerWidth,
      h / innerHeight,
    ];
  }

  function editing() {
    const field = document.activeElement;
    return !!(field?.isContentEditable || field?.matches('input,textarea,select,iframe,[role="textbox"]'));
  }

  let transportRevision = 0;
  function play(automatic = false) {
    const requested = video;
    const revision = transportRevision;
    requested.play().catch((error) => {
      if (error.name !== 'NotAllowedError') return;
      // Give the page time to start its own player first. Only retry the
      // initial autoplay request, never override pause or a user command.
      const at = requested.currentTime;
      setTimeout(async () => {
        if (requested !== video || !requested.isConnected || !requested.paused ||
            revision !== transportRevision || requested.currentTime !== at) return;
        if (automatic && !requested.muted) {
          requested.muted = true;
          try {
            await requested.play();
            if (revision === transportRevision && requested === video) send({ kind: 'mutedStart' });
            return;
          } catch {
            if (revision !== transportRevision || requested !== video) return;
            requested.muted = false;
          }
        }
        send({ kind: 'blocked' });
      }, 800);
    });
  }

  function update() {
    if (!video?.isConnected || (!video.videoWidth && !video.error)) detect();
    if (preferences && mediaAddress !== currentPart())
      configurePlayback(preferences.danmaku, preferences.highest, preferences.subtitles);
    if (!started && video?.readyState >= 1) {
      started = true;
      if (!live && resume > 0 && resume < video.duration - 2) video.currentTime = resume;
      if (video.paused && !video.ended) play(true);
    }
    const info = {
      kind: 'progress',
      title: trim(document.title),
      seconds: video?.currentTime || 0,
      speed: video?.playbackRate || 1,
      playing: !!video && !video.paused,
      muted: !!video?.muted,
      editing: editing(),
      viewport: viewport(video),
      error: video?.error?.code || 0,
      caption: video ? activeText() : '',
    };
    const status = JSON.stringify(info);
    if (status !== lastStatus) {
      send(info);
      lastStatus = status;
    }
  }

  bridge.addEventListener('message', ({ data }) => {
    if (data.mode) {
      mode = data.mode;
      if (data.resume > 0 && !started) resume = data.resume;
      detect();
    }
    if (!local && typeof data.siteDanmaku === 'boolean') {
      configurePlayback(data.siteDanmaku, data.siteHighest, data.siteSubtitles);
    }
    if (!video) return;
    if (data.action) transportRevision++;
    switch (data.action) {
      case 'toggle':
        video.paused ? play() : video.pause();
        break;
      case 'play':
        if (video.paused) play();
        break;
      case 'pause':
        video.pause();
        break;
      case 'mute':
        video.muted = !video.muted;
        break;
      case 'back':
      case 'forward':
        if (!live && Number.isFinite(video.duration))
          video.currentTime = Math.min(
            video.duration,
            Math.max(0, video.currentTime + (data.action === 'back' ? -5 : 5))
          );
        break;
      case 'speed': {
        const cycle = [1, 1.25, 1.5, 2, 0.75];
        video.playbackRate = cycle[(cycle.indexOf(video.playbackRate) + 1) % cycle.length];
        break;
      }
    }
    update();
  });

  function watchChat() {
    const rows =
      '.chat-item.danmaku-item,.chat-item[data-danmaku],.danmaku-item[data-danmaku],.chat-items [data-danmaku],.web-player-danmaku .bili-danmaku-x-dm';
    const seen = new WeakMap();
    let lastChat = -Infinity;
    const read = (node) => {
      const onScreen = node.matches('.bili-danmaku-x-dm');
      // The list and the player can both show the same comment. Use the
      // on-screen copy only if the chat list has been silent for a while.
      if (onScreen && performance.now() - lastChat < 10000) return;
      const value = trim(
        node.getAttribute('data-danmaku') ||
          (onScreen
            ? node.textContent
            : node.querySelector(
                '.danmaku-item-right, .danmaku-item-text, .danmaku-content, .chat-item-danmaku'
              )?.textContent)
      );
      if (!value || seen.get(node) === value) return;
      seen.set(node, value);
      if (!onScreen) lastChat = performance.now();
      send({ kind: 'chat', text: value });
    };
    const observer = new MutationObserver((records) => {
      for (const record of records)
        for (const node of record.type === 'childList' ? record.addedNodes : [record.target]) {
          const row = (node.nodeType === 1 ? node : node.parentElement)?.closest(rows);
          if (row) read(row);
          else if (node.nodeType === 1) node.querySelectorAll(rows).forEach(read);
        }
    });
    observer.observe(document.body, {
      childList: true,
      subtree: true,
      characterData: true,
      attributeFilter: ['data-danmaku'],
    });
  }

  document.addEventListener(
    'DOMContentLoaded',
    () => {
      send({ kind: 'ready' });
      if (live && document.body) watchChat();
      document.addEventListener('focusin', () => send({ kind: 'editing', editing: editing() }));
      document.addEventListener('focusout', () => send({ kind: 'editing', editing: false }));
      setInterval(update, 220);
      setInterval(detect, 1500);
    },
    { once: true }
  );
})();
