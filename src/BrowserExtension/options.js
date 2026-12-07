import { listOutputs } from './sinks.js';

const t = (key, ...subs) => chrome.i18n.getMessage(key, subs) || key;
const $ = id => document.getElementById(id);

for (const el of document.querySelectorAll('[data-i18n]'))
  el.textContent = t(el.dataset.i18n);
document.documentElement.lang = chrome.i18n.getUILanguage();

let state = null;
let grantMessage = null;

async function shortcut() {
  const commands = await chrome.commands.getAll();
  return commands.find(c => c.name === '_execute_action')?.shortcut || t('optionsNoShortcut');
}

function show(el, text, ok) {
  el.textContent = text;
  el.className = ok === undefined ? '' : ok ? 'ok' : 'bad';
}

async function refresh() {
  state = await chrome.runtime.sendMessage({ target: 'background', type: 'getState' }).catch(() => null);
  if (!state)
    return;

  if (!state.hostConnected)
    show($('app'), t('optionsAppNoHost'), false);
  else
    show($('app'), state.appConnected ? t('optionsAppOk') : t('errNoApp'), state.appConnected);

  if (state.session.active)
    show($('session'), state.session.deviceName ? t('optionsSessionOn', state.session.deviceName) : t('errNoDevice'), !!state.session.deviceName);
  else
    show($('session'), t('errNoSession'));

  show($('capture'), state.capturingTabId !== null ? t('optionsCaptureOn', state.capturingTitle || '') : t('optionsCaptureOff'),
    state.capturingTabId !== null ? true : undefined);

  const named = await listDevices();
  if (named) {
    grantMessage = null;
    if (state.lastError === t('errPermission')) {
      state.lastError = null;
      chrome.runtime.sendMessage({ target: 'background', type: 'clearError' }).catch(() => {});
    }
  }
  const message = grantMessage || state.lastError;
  $('error').hidden = !message;
  $('error').textContent = message || '';
}

async function listDevices() {
  const outputs = (await listOutputs()).filter(d => d.label);
  const list = $('devices');
  list.replaceChildren();
  $('grant').hidden = outputs.length > 0;
  $('grantHint').hidden = outputs.length > 0;
  for (const output of outputs) {
    const li = document.createElement('li');
    li.textContent = output.label;
    if (state?.session.deviceName && output.label.toLowerCase().includes(state.session.deviceName.toLowerCase()))
      li.className = 'match';
    list.append(li);
  }
  return outputs.length > 0;
}

// The microphone permission is what makes the browser reveal output names. On a PC without any
// microphone getUserMedia fails before prompting, so the permission has to be set in site settings.
function openSiteSettings() {
  const scheme = navigator.userAgent.includes(' Edg/') ? 'edge' : 'chrome';
  chrome.tabs.create({ url: `${scheme}://settings/content/siteDetails?site=${encodeURIComponent(location.origin)}` });
}

$('grant').addEventListener('click', async () => {
  try {
    const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
    stream.getTracks().forEach(track => track.stop());
  }
  catch (e) {
    if (e.name === 'NotFoundError' || e.name === 'NotReadableError' || e.name === 'NotAllowedError') {
      grantMessage = t(e.name === 'NotAllowedError' ? 'errGrantBlocked' : 'errNoMicrophone');
      openSiteSettings();
    }
    else {
      grantMessage = t('errGrant', e.message);
    }
  }
  await refresh();
});
$('grantSettings').addEventListener('click', e => { e.preventDefault(); openSiteSettings(); });

$('version').textContent = 'v' + chrome.runtime.getManifest().version;
$('how2').textContent = t('optionsHow2', await shortcut());
await refresh();
setInterval(refresh, 2000);
