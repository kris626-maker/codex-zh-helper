(function () {
  var TARGET_CONFIG_ID = '72216192';
  var TARGET_LOCALE = __LOCALE_JSON__;
  var state = globalThis.__duapiCodexZhState || {
    configId: TARGET_CONFIG_ID,
    locale: TARGET_LOCALE,
    patchedClients: 0,
    patchedConfigs: 0,
    lastPatchedAt: 0
  };
  state.locale = TARGET_LOCALE;
  try { globalThis.__duapiCodexZhState = state; } catch (_) {}

  function patchDynamicConfig(cfg) {
    if (!cfg || (typeof cfg !== 'object' && typeof cfg !== 'function')) return cfg;
    if (cfg.__duapiPatchedCfg) return cfg;
    try {
      Object.defineProperty(cfg, '__duapiPatchedCfg', { value: true, configurable: true });
    } catch (_) {}

    if (typeof cfg.get === 'function') {
      var origGet = cfg.get;
      try {
        Object.defineProperty(cfg, 'get', {
          configurable: true,
          value: function (key, defaultVal) {
            if (key === 'enable_i18n') return true;
            if (key === 'locale_source') return 'SYSTEM';
            return origGet.call(this, key, defaultVal);
          }
        });
      } catch (_) {}
    }

    try {
      if (cfg.value && typeof cfg.value === 'object') {
        cfg.value.enable_i18n = true;
        cfg.value.locale_source = 'SYSTEM';
      }
    } catch (_) {}

    state.patchedConfigs += 1;
    state.lastPatchedAt = Date.now();
    return cfg;
  }

  function patchStatsigClient(client) {
    if (!client || (typeof client !== 'object' && typeof client !== 'function')) return;
    if (client.__duapiPatchedClient) return;

    var origDynamic = client.getDynamicConfig;
    var origLayer = client.getLayer;
    if (typeof origDynamic !== 'function' && typeof origLayer !== 'function') return;

    var didPatch = false;
    try {
      if (typeof origDynamic === 'function') {
        Object.defineProperty(client, 'getDynamicConfig', {
          configurable: true,
          value: function (name) {
            var res = origDynamic.apply(this, arguments);
            return String(name) === TARGET_CONFIG_ID ? patchDynamicConfig(res) : res;
          }
        });
        didPatch = true;
      }
      if (typeof origLayer === 'function') {
        Object.defineProperty(client, 'getLayer', {
          configurable: true,
          value: function (name) {
            var res = origLayer.apply(this, arguments);
            return String(name) === TARGET_CONFIG_ID ? patchDynamicConfig(res) : res;
          }
        });
        didPatch = true;
      }
      if (didPatch) {
        Object.defineProperty(client, '__duapiPatchedClient', { value: true, configurable: true });
        state.patchedClients += 1;
        state.lastPatchedAt = Date.now();
      }
    } catch (_) {}
  }

  function scanStatsigGlobal() {
    var root = null;
    try { root = globalThis.__STATSIG__; } catch (_) {}
    if (!root || typeof root !== 'object') return;
    patchStatsigClient(root);
    patchStatsigClient(root.firstInstance);
    patchStatsigClient(root.instance);
    if (root.instances && typeof root.instances === 'object') {
      Object.keys(root.instances).forEach(function (k) {
        patchStatsigClient(root.instances[k]);
      });
    }
  }

  // Align browser navigator locale to target locale
  try {
    var baseLang = TARGET_LOCALE.split('-')[0] || 'zh';
    Object.defineProperty(Navigator.prototype, 'language', {
      configurable: true,
      get: function () { return TARGET_LOCALE; }
    });
    Object.defineProperty(Navigator.prototype, 'languages', {
      configurable: true,
      get: function () { return [TARGET_LOCALE, baseLang]; }
    });
  } catch (_) {}

  // Trap future globalThis.__STATSIG__ assignment for immediate 0ms patching
  try {
    if (typeof globalThis.__STATSIG__ === 'undefined') {
      var statsigBacking = undefined;
      Object.defineProperty(globalThis, '__STATSIG__', {
        configurable: true,
        enumerable: true,
        get: function () { return statsigBacking; },
        set: function (val) {
          statsigBacking = val;
          try { scanStatsigGlobal(); } catch (_) {}
        }
      });
    }
  } catch (_) {}

  scanStatsigGlobal();
  var ticks = 0;
  var poll = window.setInterval(function () {
    scanStatsigGlobal();
    ticks += 1;
    if (ticks >= 600 || (state.patchedClients > 0 && state.patchedConfigs > 0)) {
      window.clearInterval(poll);
    }
  }, 25);

  return JSON.stringify({
    status: state.patchedClients > 0 && state.patchedConfigs > 0 ? 'ok' : 'pending',
    configId: TARGET_CONFIG_ID,
    locale: TARGET_LOCALE,
    patchedClients: state.patchedClients,
    patchedConfigs: state.patchedConfigs
  });
})();
