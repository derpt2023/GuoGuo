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
  let previous = '',
    style,
    lastStatus = '';
  const player =
    '.bpx-player-video-area, .bpx-player-container, .bilibili-player, .bilibili-live-player-video-area, #live-player, #bilibili-player';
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

  function play() {
    const requested = video;
    requested.play().catch((error) => {
      // Site code may replace a pending play request with its own muted autoplay.
      if (error.name === 'NotAllowedError')
        setTimeout(() => {
          if (requested === video && video.paused && !video.currentTime) send({ kind: 'blocked' });
        }, 1500);
    });
  }

  function update() {
    if (!video?.isConnected || (!video.videoWidth && !video.error)) detect();
    if (!started && video?.readyState >= 1) {
      started = true;
      if (!live && resume > 0 && resume < video.duration - 2) video.currentTime = resume;
      if (video.paused && !video.ended) play();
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
    if (!video) return;
    switch (data.action) {
      case 'toggle':
        video.paused ? play() : video.pause();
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
