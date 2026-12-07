// Plays the captured tab audio on a chosen output device.

import { findSink } from './sinks.js';

let stream = null;
let context = null;

async function start(streamId, deviceName) {
  stop();

  // Resolve the device first: a failed start must not leave the tab muted
  const sink = await findSink(deviceName);
  if (!sink.id)
    return { ok: false, code: sink.code };

  stream = await navigator.mediaDevices.getUserMedia({
    audio: { mandatory: { chromeMediaSource: 'tab', chromeMediaSourceId: streamId } },
    video: false,
  });
  for (const track of stream.getAudioTracks())
    track.addEventListener('ended', () => chrome.runtime.sendMessage({ target: 'background', type: 'ended' }));

  context = new AudioContext({ latencyHint: 'interactive' });
  await context.setSinkId(sink.id);
  context.createMediaStreamSource(stream).connect(context.destination);
  return { ok: true };
}

async function setSink(deviceName) {
  if (!context)
    return { ok: false, code: 'idle' };
  const sink = await findSink(deviceName);
  if (!sink.id)
    return { ok: false, code: sink.code };
  await context.setSinkId(sink.id);
  return { ok: true };
}

function stop() {
  stream?.getTracks().forEach(track => track.stop());
  stream = null;
  context?.close();
  context = null;
}

chrome.runtime.onMessage.addListener((message, sender, sendResponse) => {
  if (message?.target !== 'offscreen')
    return;

  let work;
  switch (message.type) {
    case 'start': work = start(message.streamId, message.deviceName); break;
    case 'setSink': work = setSink(message.deviceName); break;
    case 'stop': stop(); work = Promise.resolve({ ok: true }); break;
    case 'status': work = Promise.resolve({ capturing: !!stream }); break;
    default: return;
  }
  work.then(sendResponse, e => {
    if (message.type === 'start')
      stop();
    sendResponse({ ok: false, code: 'error', error: e.message });
  });
  return true;
});
