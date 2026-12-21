'use strict';
const paths = {
  download: 'M12 3v12m-5-5 5 5 5-5M4 15v4q0 2 2 2h12q2 0 2-2v-4',
  home: 'M3 10 12 3l9 7v10a1 1 0 0 1-1 1h-5v-8H9v8H4a1 1 0 0 1-1-1Z',
  library: 'M3 5h4v15H3Zm8-2v17m4-15 5-1 2 15-5 1z',
  settings:
    'M10 2h4l.7 2.5 2 .9L19 4.3l2.7 3.6-1.8 2v4l1.8 2-2.7 3.7-2.3-1-2 .9L14 22h-4l-.7-2.5-2-.9-2.3 1-2.7-3.7 1.8-2v-4l-1.8-2L5 4.3l2.3 1.1 2-.9z M15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
  keys: 'M4 5h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V7q0-2 2-2M6 9h.1M10 9h.1M14 9h.1M18 9h.1M6 12h.1M10 12h.1M14 12h.1M18 12h.1M8 15h8',
  tools: 'M4 5h4m4 0h8M4 12h9m4 0h3M4 19h2m4 0h10M8 3h4v4H8Zm5 7h4v4h-4Zm-7 7h4v4H6Z',
  help: 'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0 M9 9a3 3 0 1 1 5 2.2q-2 1.3-2 2.8M12 17h.01',
  direction: 'M21 3 3 10.5l7.7 2.8 2.8 7.7Z',
  radar:
    'M21.5 9a10 10 0 1 1-6.5-6.5M17.8 10.5a6 6 0 1 1-4.3-4.3M13.6 12a1.6 1.6 0 1 1-3.2 0 1.6 1.6 0 1 1 3.2 0M13 11l8-8',
  immersive:
    'M8 3H4a1 1 0 0 0-1 1v4m13-5h4a1 1 0 0 1 1 1v4M3 16v4a1 1 0 0 0 1 1h4m8 0h4a1 1 0 0 0 1-1v-4M9 9l8 3-3.5 1.5L12 17z',
  autoPause: 'M4 5h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V7q0-2 2-2M9.5 9v6m5-6v6',
  danmaku: 'M5 5h15q2 0 2 2v9q0 2-2 2H9l-5 3v-3q-2 0-2-2V7q0-2 3-2 M6 10h4m4 0h4M9 14h6',
  dialog: 'M3 16V7q0-3 3-3h12q3 0 3 3v8q0 3-3 3h-6l-5 3v-3H6q-3 0-3-2 M7 9h10M7 13h6',
  file: 'M2 8V6q0-2 2-2h5l2 3h9q2 0 2 2v8q0 3-3 3H5q-3 0-3-3zM2 10h20',
  play: 'M6 4q0-1 1-.5l13 8q1 .5 0 1l-13 8Q6 21 6 20Z',
  link: 'M10 14a5 5 0 0 0 7 0l3-3a5 5 0 0 0-7-7l-2 2m3 4a5 5 0 0 0-7 0l-3 3a5 5 0 0 0 7 7l2-2',
  next: 'm9 5 7 7-7 7',
  close: 'm5 5 14 14M19 5 5 19',
  min: 'M4 12h16',
  max: 'M5 5h14v14H5Z',
  star: 'm12 2 3 6.5L22 10l-5 5 .9 7-5.9-3.4L6 22l1-7-5-5 7-1.5Z',
  history: 'M3 11a9 9 0 1 1 2 7M3 5v6h6m3-4v6l3 2',
  video: 'M4 4h16q2 0 2 2v12q0 2-2 2H4q-2 0-2-2V6q0-2 2-2M10 9l5 3-5 3z',
  clipboard: 'M9 4H6q-2 0-2 2v13q0 2 2 2h12q2 0 2-2V6q0-2-2-2h-3M9 2h6v5H9ZM8 12h8m-8 4h5',
  pin: 'M17 3H7l1 7-4 5h16l-4-5zM12 15v7',
  eye: 'M2 12Q12-4 22 12 12 28 2 12M15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0',
  check: 'm4 12 5 5L20 6',
  back: 'M3 6v12l9-6zm9 6 9-6v12z',
  forward: 'M21 6v12l-9-6zm-9 6L3 6v12z',
};
const icon = (name, size = 20) =>
  '<svg width="' +
  size +
  '" height="' +
  size +
  '" viewBox="0 0 24 24" fill="' +
  (name === 'play' ? 'currentColor' : 'none') +
  '" stroke="currentColor" stroke-width="1.85" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true"><path d="' +
  paths[name] +
  '"/></svg>';
