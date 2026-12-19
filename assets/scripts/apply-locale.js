(async function () {
  var locale = __LOCALE_JSON__;
  var deadline = Date.now() + 8000;
  while ((!window.electronBridge || typeof window.electronBridge.sendMessageFromView !== 'function') && Date.now() < deadline) {
    await new Promise(function (resolve) { window.setTimeout(resolve, 100); });
  }

  var bridge = window.electronBridge;
  if (!bridge || typeof bridge.sendMessageFromView !== 'function') {
    return JSON.stringify({ status: 'partial', reason: 'electron-bridge-unavailable', locale: locale });
  }

  var reqId = 'duapi-codex-zh-' + Date.now() + '-' + Math.random().toString(16).slice(2);
  var resp = await new Promise(function (resolve) {
    var timer = null;
    var handleMessage = function (evt) {
      var data = evt && evt.data;
      if (!data || data.type !== 'fetch-response' || data.requestId !== reqId) return;
      window.removeEventListener('message', handleMessage);
      if (timer) window.clearTimeout(timer);
      resolve(data);
    };
    window.addEventListener('message', handleMessage);
    timer = window.setTimeout(function () {
      window.removeEventListener('message', handleMessage);
      resolve({ responseType: 'timeout' });
    }, 8000);

    Promise.resolve(bridge.sendMessageFromView({
      type: 'fetch',
      requestId: reqId,
      method: 'POST',
      url: 'vscode://codex/set-setting',
      body: JSON.stringify({ key: 'localeOverride', value: locale })
    })).catch(function (err) {
      window.removeEventListener('message', handleMessage);
      if (timer) window.clearTimeout(timer);
      resolve({ responseType: 'error', error: String(err) });
    });
  });

  if (resp && resp.responseType === 'success') {
    window.setTimeout(function () { window.location.reload(); }, 600);
    return JSON.stringify({ status: 'ok', locale: locale });
  }
  return JSON.stringify({ status: 'partial', locale: locale, response: resp });
})();
