// Maps a Windows audio endpoint name (as shown by WindowRelay) to the browser's output device ID.
// Browser device IDs are hashed per origin, so names are the only shared key. Names are only
// exposed once the extension has been allowed to use the microphone (see the options page).

const VIRTUAL_IDS = new Set(['default', 'communications']);

export async function listOutputs() {
  const devices = await navigator.mediaDevices.enumerateDevices();
  return devices.filter(d => d.kind === 'audiooutput' && !VIRTUAL_IDS.has(d.deviceId));
}

/** @returns {Promise<{id?: string, code?: 'permission' | 'device'}>} */
export async function findSink(deviceName) {
  const outputs = (await listOutputs()).filter(d => d.label);
  if (outputs.length === 0)
    return { code: 'permission' };

  const wanted = normalize(deviceName);
  const match = outputs.find(d => normalize(d.label) === wanted)
    ?? outputs.find(d => normalize(d.label).includes(wanted) || wanted.includes(normalize(d.label)));
  return match ? { id: match.deviceId } : { code: 'device' };
}

function normalize(name) {
  return (name || '').trim().toLowerCase();
}
