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
    configured = false,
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
    // Keep native rendering, timing and the site's switch intact. Removing
    // the marker restores the player's own opacity, including user settings.
    '[data-gg-projected]{opacity:0!important;pointer-events:none!important}',
    '[data-gg-projected] *{pointer-events:none!important}',
    'html[data-gg=immersive] *{visibility:hidden!important}',
    'html[data-gg=immersive] video[data-gg-fit]{visibility:visible!important;pointer-events:none!important}',
    'html[data-gg=immersive] video::-webkit-media-controls{display:none!important}',
  ].join('\n');

  function ensureStyle() {
    if (style?.isConnected) return;
    style = document.createElement('style');
    style.textContent = styles;
    document.documentElement.append(style);
  }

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
      ensureStyle();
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
    reportAuthor();
  }

  const videoSite = /^(www\.)?bilibili\.com$/.test(location.hostname);
  const videoId = () => videoSite && location.pathname.match(/^\/video\/(BV[\da-zA-Z]{10}|av\d+)\/?$/)?.[1];
  const room = () => live && /^\/\d+\/?$/.test(location.pathname);

  // Restrict public metadata to the current video (the site may navigate
  // without replacing the document). Never inspect the viewer's profile.
  function videoData() {
    const data = window.__INITIAL_STATE__?.videoData;
    const id = videoId();
    return data && id && (data.bvid === id || 'av' + data.aid === id) ? data : null;
  }

  let lastFace = '', lastPage;
  function reportAuthor() {
    const page = location.pathname.replace(/\/$/, '');
    const data = videoData();
    let face;
    if (room()) {
      const avatar = document.querySelector('.header-left .live-profile .avatar .blive-avatar-face');
      face = avatar?.style.backgroundImage.match(/^url\(["']?([^"')]+)["']?\)$/)?.[1];
    } else if (videoId()) {
      face = data?.owner?.face ||
        document.querySelector('.up-info-container .up-avatar img.bili-avatar-face')?.src;
    }
    const key = face?.match(/^(?:https:)?\/\/i[012]\.hdslb\.com\/bfs\/face\/([a-f0-9]{40}\.(?:jpg|jpeg|png|webp|gif))(?:@[\w_!.-]+)?$/)?.[1];
    // SPA navigation can retain the old avatar until the new uploader mounts.
    if (!key || (key === lastFace && (lastPage === page || !data))) return;
    lastFace = key;
    lastPage = page;
    send({ kind: 'author', text: key });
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
    const page = query.get('p'), cid = query.get('cid');
    const part = /^[1-9]\d*$/.test(page) ? page : /^[1-9]\d*$/.test(cid) ? 'cid' + cid : '1';
    return location.pathname.replace(/\/$/, '') + ':' + part;
  }

  function videoSwitch(box) {
    return box?.querySelector('.bpx-player-dm-switch input[type=checkbox], .bui-danmaku-switch-input');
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
    const dm = videoSwitch(box);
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

  // Live unmounts its controls while idle. Cache the observed state and
  // ignore the previous tooltip while a click is being applied.
  const show = (el, type) => el?.dispatchEvent(new MouseEvent(type, { bubbles: true }));
  const liveTip = (node) => trim(node.querySelector('.tip')?.textContent);
  const isChatTip = (text) => /^(开启|打开|关闭)弹幕$/.test(text);
  let liveEnabled, liveControl, nextProbe = 0, switchUntil = 0;
  function liveSwitch(controls, probe) {
    const toggles = controls.querySelectorAll('.right-area .tip-wrap');
    if (probe) for (const node of toggles) show(node, 'mouseenter');
    const control = [...toggles].find((node) => isChatTip(liveTip(node)));
    if (!control) return;
    liveControl = control;
    liveEnabled = liveTip(control) === '关闭弹幕';
    if (probe) for (const node of toggles) show(node, 'mouseleave');
    return control;
  }

  function applyLivePreferences(request = pending, attempt = 0) {
    if (request !== pending || (!request.dm && !request.quality) ||
        mediaAddress !== currentPart() || !video?.isConnected) return;
    show(video, 'mousemove');
    const controls = video.closest('.live-player-mounter')?.querySelector('.live-web-player-controller');
    if (pending.dm) {
      const icon = controls && liveSwitch(controls, true)?.querySelector('.icon');
      if (icon) {
        pending.dm = false;
        if (liveEnabled !== preferences.danmaku) icon.click();
      } else if (attempt < 3) {
        // Controls may mount and disappear between two 500 ms preference ticks.
        setTimeout(() => applyLivePreferences(request, attempt + 1), 100);
      }
    }
    if (controls && pending.quality) {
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

  // Toggle the current site's switch, not the launcher's startup preference.
  // A live player may mount the controller only after a mousemove. Retry the
  // lookup, never the click, and cancel a pending pair of opposite requests.
  let switchRetry;
  function toggleChat(part = currentPart(), attempt = 0) {
    if (!attempt && switchRetry) {
      clearTimeout(switchRetry);
      switchRetry = null;
      return;
    }
    switchRetry = null;
    if (part !== currentPart()) return;
    if (!videoId() && !room()) return send({ kind: 'chatUnavailable' });
    if (pending) pending.dm = false;
    if (!video?.isConnected) detect();
    if (live) {
      show(video, 'mousemove');
      const controls = video?.closest('.live-player-mounter')?.querySelector('.live-web-player-controller');
      const icon = controls && performance.now() >= switchUntil && liveSwitch(controls, true)?.querySelector('.icon');
      if (icon) {
        const enabled = !liveEnabled;
        icon.click();
        send({ kind: 'chatSwitched', enabled });
        return;
      }
    } else {
      const dm = videoSwitch(video?.closest('.bpx-player-container,.bilibili-player'));
      if (dm && !dm.disabled) {
        dm.click();
        syncChat();
        send({ kind: 'chatSwitched', enabled: dm.checked });
        return;
      }
    }
    if (attempt < 15) switchRetry = setTimeout(() => toggleChat(part, attempt + 1), 100);
    else send({ kind: 'chatUnavailable' });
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
  // Bilibili can reset volume while initializing its player. WebView2
  // then pauses a muted autoplay before the clock has begun to advance.
  // Retry once only on the very first frame, never after a user gesture.
  for (const type of ['pointerdown', 'keydown'])
    document.addEventListener(type, (event) => {
      if (event.isTrusted) transportRevision++;
    }, true);

  function confirmStart(requested, revision, part) {
    if (revision !== transportRevision || requested !== video || !requested.isConnected ||
        part !== currentPart() || !requested.paused || requested.ended || requested.error ||
        requested.currentTime > .6 || requested.readyState < 2) return;
    requested.muted = true;
    requested.play().catch(() => {
      if (revision === transportRevision && requested === video) send({ kind: 'blocked' });
    });
  }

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
            if (revision === transportRevision && requested === video) {
              send({ kind: 'mutedStart' });
              if (videoId() && at < .1)
                setTimeout(confirmStart, 1400, requested, revision, currentPart());
            }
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

  // A same-document part switch can change the address before the old
  // media element is replaced. Don't pair the old clock with the new URL.
  let lastMedia;
  document.addEventListener('loadedmetadata', (event) => {
    if (event.target === video) lastMedia = null;
  }, true);

  function mediaReady() {
    if (!started || !video?.isConnected || video.readyState < 2 || video.error ||
        video.seeking || !Number.isFinite(video.currentTime)) return false;
    if (!videoId()) return true;
    const part = currentPart();
    if (lastMedia && lastMedia.part !== part && lastMedia.video === video &&
        video.currentSrc && lastMedia.src === video.currentSrc && lastMedia.duration === video.duration &&
        video.currentTime > 0 && video.currentTime >= lastMedia.time) {
      // The site may also update the URL *after* loading a new stream.
      // Bound the wait so a reused media element cannot freeze history.
      lastMedia.until ??= performance.now() + 1500;
      if (performance.now() < lastMedia.until) return false;
    }
    lastMedia = { part, video, src: video.currentSrc, duration: video.duration, time: video.currentTime };
    return true;
  }

  function update() {
    if (!video?.isConnected || (!video.videoWidth && !video.error)) detect();
    if (preferences && mediaAddress !== currentPart())
      configurePlayback(preferences.danmaku, preferences.highest, preferences.subtitles);
    if (configured && !started && video?.readyState >= 1) {
      started = true;
      if (!live && resume > 0 && resume < video.duration - 2) video.currentTime = resume;
      if (video.paused && !video.ended) play(true);
    }
    const info = {
      kind: 'progress',
      mediaReady: mediaReady(),
      title: trim(document.title),
      seconds: video?.currentTime || 0,
      duration: !live && Number.isFinite(video?.duration) ? video.duration : 0,
      speed: video?.playbackRate || 1,
      playing: !!video && !video.paused,
      muted: !!video?.muted,
      editing: editing(),
      viewport: viewport(video),
      error: video?.error?.code || 0,
      caption: video ? activeText() : '',
    };
    // A paused part may share the title and timestamp of the previous one.
    const status = location.href + '\n' + JSON.stringify(info);
    if (status !== lastStatus) {
      send(info);
      lastStatus = status;
    }
    syncChat();
  }

  bridge.addEventListener('message', ({ data }) => {
    if (typeof data.projection === 'boolean') projection = data.projection;
    if (data.mode) {
      mode = data.mode;
      configured = true;
      if (data.resume > 0 && !started) resume = data.resume;
      detect();
    }
    if (!local && typeof data.siteDanmaku === 'boolean') {
      configurePlayback(data.siteDanmaku, data.siteHighest, data.siteSubtitles);
    }
    if (data.action === 'chatToggle') return toggleChat();
    if (!video) { stopChat(); return; }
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
      case 'seek':
        if (!live && Number.isFinite(video.duration) && Number.isFinite(data.fraction))
          video.currentTime = video.duration * Math.max(0, Math.min(1, data.fraction));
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

  // Observe only the player's own danmaku layer. It already applies timing,
  // speed, density and moderation. Never read comments, nicknames or captions.
  let projection = false, chat = null;
  function siteEnabled(box) {
    if (!box?.isConnected || (pending?.dm && !preferences.danmaku)) return false;
    if (!live) {
      const dm = videoSwitch(box);
      return dm?.checked === true && !dm.disabled;
    }
    if (performance.now() < switchUntil) return liveEnabled === true;
    const controls = box.querySelector('.live-web-player-controller');
    const probe = liveEnabled === undefined && performance.now() >= nextProbe;
    if (probe) {
      show(video, 'mousemove');
      nextProbe = performance.now() + 500;
    }
    if (controls) liveSwitch(controls, probe);
    return liveEnabled === true;
  }

  function enabled(session) {
    return projection && session === chat && session.part === currentPart() &&
      session.video === video && video?.isConnected && siteEnabled(session.box);
  }

  function active(session) {
    return enabled(session) && !video.paused && !video.seeking && !video.ended && video.readyState >= 2;
  }

  function stopChat() {
    if (!chat) return;
    chat.layer?.removeAttribute('data-gg-projected');
    chat.observer.disconnect();
    chat.request?.abort();
    chat = null;
    send({ kind: 'resetChat' });
  }

  function project(session, text) {
    const now = performance.now();
    if (!text) return;
    // A busy room can recycle DOM rows or show the same message on two layers.
    if (now - session.window >= 1000) { session.recent.clear(); session.window = now; }
    if (session.recent.size >= 16 || session.recent.has(text)) return;
    session.recent.add(text);
    send({ kind: 'chat', playing: true, enabled: true, text });
  }

  function observeChat(session) {
    const seen = new WeakMap();
    const selector = '.bili-danmaku-x-dm, .chat-item[data-danmaku]';
    const read = (row) => {
      const screen = session.layer?.contains(row) && row.matches('.bili-danmaku-x-dm');
      const item = session.list?.contains(row) && row.matches('.chat-item');
      if (!screen && !item) return;
      const value = trim(screen ? row.textContent : row.getAttribute('data-danmaku'));
      if (!value || seen.get(row) === value) return;
      if (screen && !session.rendered) {
        session.rendered = true;
        session.request?.abort();
        session.cues = null;
      }
      seen.set(row, value);
      project(session, value);
    };
    session.observer = new MutationObserver((records) => {
      if (!active(session)) return;
      for (const record of records) {
        for (const node of record.type === 'childList' ? record.addedNodes : [record.target]) {
          const row = (node.nodeType === 1 ? node : node.parentElement)?.closest(selector);
          if (row) read(row);
          else if (node.nodeType === 1) node.querySelectorAll(selector).forEach(read);
        }
      }
    });
    for (const root of [session.layer, session.list]) if (root)
      session.observer.observe(root, {
        childList: true, subtree: true, characterData: true, attributeFilter: ['data-danmaku'],
      });
  }

  // A canvas renderer exposes no individual rows. Use only public, anonymous
  // timed comments for the exact part, never the viewer's account or tokens.
  let nextXml = 0;
  async function loadCanvasChat(session) {
    const query = new URLSearchParams(location.search);
    const p = Number(query.get('p') || 1);
    const pages = videoData()?.pages;
    const cid = pages?.find((page) => query.has('p') || !query.has('cid') ?
      page.page === p : page.cid === Number(query.get('cid')))?.cid;
    if (!Number.isSafeInteger(cid) || cid <= 0 || performance.now() < nextXml) return;
    nextXml = performance.now() + 3000;
    session.request = new AbortController();
    const timeout = setTimeout(() => session.request.abort(), 5000);
    try {
      const response = await fetch('https://api.bilibili.com/x/v1/dm/list.so?oid=' + cid, {
        credentials: 'omit', redirect: 'error', signal: session.request.signal,
      });
      if (!response.ok || !/^(text|application)\/xml\b/i.test(response.headers.get('content-type'))) return;
      const reader = response.body.getReader(), decoder = new TextDecoder();
      let count = 0, xml = '';
      while (true) {
        const { done, value } = await reader.read();
        if (done) break;
        count += value.length;
        if (count > 2 * 1024 * 1024 || !enabled(session)) { session.request.abort(); return; }
        xml += decoder.decode(value, { stream: true });
      }
      if (!enabled(session) || session.rendered || /<!DOCTYPE/i.test(xml)) return;
      const doc = new DOMParser().parseFromString(xml + decoder.decode(), 'application/xml');
      if (doc.documentElement.nodeName !== 'i' || doc.querySelector('parsererror')) return;
      const cues = [];
      for (const row of doc.querySelectorAll('i > d[p]')) {
        const [at, type] = row.getAttribute('p').split(',', 2).map(Number);
        if (Number.isFinite(at) && at >= 0 && type >= 1 && type <= 6)
          cues.push({ at, text: trim(row.textContent) });
        if (cues.length >= 10000) break;
      }
      session.cues = cues.sort((a, b) => a.at - b.at);
      session.index = 0;
      session.since = video.currentTime - .35;
    } catch { /* Unavailable public list: keep watching the native layer. */ }
    finally { clearTimeout(timeout); }
  }

  function syncChat() {
    if (!projection || !video || !(videoId() || room())) return stopChat();
    const box = video.closest(live ? '.live-player-mounter' : '.bpx-player-container,.bilibili-player');
    const part = currentPart();
    if (chat && chat.part !== part) liveEnabled = undefined;
    if (!siteEnabled(box)) return stopChat();
    const layer = box.querySelector(live ? '.web-player-danmaku' :
      '.bpx-player-render-dm-wrap,.bpx-player-row-dm-wrap,.bpx-player-dm-wrap');
    const list = live && (!layer || layer.querySelector('canvas')) ?
      document.querySelector('.chat-history-panel .chat-items') : null;
    if (chat && (chat.video !== video || chat.part !== part || chat.layer !== layer || chat.list !== list))
      stopChat();
    if (!layer && !list) return;
    if (!chat) {
      chat = { box, layer, list, part, video, recent: new Set(), window: performance.now() };
      observeChat(chat);
    }
    // Only the active player's danmaku layer, never the chat list, subtitle
    // panel, video or controls. Keep it hidden through pauses and seeks.
    if (layer) {
      ensureStyle();
      layer.toggleAttribute('data-gg-projected', true);
    }
    if (!active(chat)) return;
    if (!live && !chat.rendered && !chat.request && layer.querySelector('canvas'))
      loadCanvasChat(chat);
    if (chat.cues) {
      const time = video.currentTime;
      while (chat.index < chat.cues.length && chat.cues[chat.index].at <= time) {
        const cue = chat.cues[chat.index++];
        if (cue.at > chat.since && time - cue.at < 1) project(chat, cue.text);
      }
      chat.since = time;
    }
  }

  // A pause keeps both the projected rows and the timed comment cursor.
  for (const type of ['seeking', 'emptied', 'ended']) {
    document.addEventListener(type, (event) => {
      if (event.target !== video) return;
      if (type === 'seeking' || type === 'emptied') send({ kind: 'resetCues' });
      if (!chat) return;
      chat.recent.clear();
      chat.index = 0;
      chat.since = video.currentTime - .1;
      send({ kind: 'resetChat' });
    }, true);
  }
  for (const type of ['pause', 'play', 'seeked', 'ended']) {
    document.addEventListener(type, (event) => {
      if (event.target === video) update();
    }, true);
  }

  document.addEventListener('change', (event) => {
    if (projection && !live && event.target === videoSwitch(video?.closest('.bpx-player-container,.bilibili-player')))
      syncChat();
  }, true);
  if (live) document.addEventListener('click', (event) => {
    const toggle = event.target.closest?.('.live-web-player-controller .right-area .tip-wrap');
    if (!toggle) return;
    const tip = liveTip(toggle);
    if (toggle !== liveControl && !isChatTip(tip)) return;
    if (pending) pending.dm = false;
    const previous = isChatTip(tip) ? tip === '关闭弹幕' : liveEnabled;
    liveEnabled = previous === undefined ? undefined : !previous;
    nextProbe = switchUntil = performance.now() + 350;
    stopChat();
  }, true);

  document.addEventListener(
    'DOMContentLoaded',
    () => {
      send({ kind: 'ready' });
      document.addEventListener('focusin', () => send({ kind: 'editing', editing: editing() }));
      document.addEventListener('focusout', () => send({ kind: 'editing', editing: false }));
      setInterval(update, 220);
      setInterval(detect, 1500);
    },
    { once: true }
  );
})();
