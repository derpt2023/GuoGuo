// Local fallback for Windows installations without a WIC WebP decoder.
// Decode only the requested grayscale layer, at the radar's sampling size.
window.chrome.webview.addEventListener('message', async ({ data }) => {
  if (data.type !== 'decodeLayer') return;
  const reply = { action: 'layerReady', value: data.id };
  try {
    const image = new Image();
    image.src = 'data:image/webp;base64,' + data.webp;
    await image.decode();
    const width = image.naturalWidth, height = image.naturalHeight;
    if (width > 6400 || height > 6400) return;
    const canvas = document.createElement('canvas');
    const w = canvas.width = (width + 2) >> 2;
    const h = canvas.height = (height + 2) >> 2;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(image, 0, 0, w, h);
    const rgba = ctx.getImageData(0, 0, w, h).data;
    const gray = new Uint8Array(w * h);
    for (let i = 0; i < gray.length; i++) gray[i] = rgba[i * 4 + 1];
    let plane = '';
    for (let i = 0; i < gray.length; i += 16384)
      plane += String.fromCharCode(...gray.subarray(i, i + 16384));
    Object.assign(reply, { width, height, pixels: btoa(plane) });
  } catch {
    // Invalid optional layers are skipped. Always release the waiting worker.
  } finally {
    window.chrome.webview.postMessage(reply);
  }
});
