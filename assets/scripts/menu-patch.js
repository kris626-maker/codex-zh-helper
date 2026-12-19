(function () {
  var dict = __MENU_DICT_JSON__;
  var loadLog = [];
  var electronMod = null;

  function tryRequire(tag, fn) {
    try {
      var mod = fn();
      loadLog.push(tag + ':ok');
      return mod || null;
    } catch (e) {
      loadLog.push(tag + ':' + (e && e.message ? e.message : String(e)));
      return null;
    }
  }

  if (typeof require === 'function') {
    electronMod = tryRequire('require', function () { return require('electron'); });
  }
  if (!electronMod && typeof process !== 'undefined' && process.mainModule && process.mainModule.require) {
    electronMod = tryRequire('mainModule', function () { return process.mainModule.require('electron'); });
  }
  if (!electronMod && typeof process !== 'undefined' && typeof process.getBuiltinModule === 'function') {
    electronMod = tryRequire('builtin', function () { return process.getBuiltinModule('electron'); });
  }
  if (!electronMod && typeof process !== 'undefined' && typeof process.getBuiltinModule === 'function') {
    electronMod = tryRequire('createRequire', function () {
      var Module = process.getBuiltinModule('module');
      var req = Module.createRequire(process.cwd() + '/duapi-codex-zh.cjs');
      return req('electron');
    });
  }

  if (!electronMod || !electronMod.Menu) {
    return JSON.stringify({
      status: 'skipped',
      reason: 'electron-menu-unavailable',
      attempts: loadLog
    });
  }

  var Menu = electronMod.Menu;
  var translatedCount = 0;
  var inspectedCount = 0;
  var missed = [];
  var missedSet = Object.create(null);

  function matchDynamic(label) {
    var m = /^Go to Chat (\d+)$/.exec(label);
    if (m) return '转到对话 ' + m[1];
    var m2 = /^About (.+)$/.exec(label);
    if (m2) return '关于 ' + m2[1];
    return null;
  }

  function normalizeKey(label) {
    return label.replace(/&/g, '').trim();
  }

  function translateItem(item) {
    if (!item) return;
    var raw = item.label || '';
    if (raw) {
      inspectedCount += 1;
      var clean = normalizeKey(raw);
      var hit = Object.prototype.hasOwnProperty.call(dict, raw)
        ? dict[raw]
        : (Object.prototype.hasOwnProperty.call(dict, clean) ? dict[clean] : matchDynamic(clean));
      if (hit) {
        item.label = hit;
        translatedCount += 1;
      } else if (clean !== 'Codex' && clean !== 'ChatGPT' && !/[\u3400-\u9fff]/.test(clean) && !missedSet[clean]) {
        missedSet[clean] = true;
        missed.push(clean);
      }
    }
    if (item.submenu && Array.isArray(item.submenu.items)) {
      item.submenu.items.forEach(translateItem);
    }
  }

  function translateMenu(menu) {
    if (!menu || !Array.isArray(menu.items)) return;
    menu.items.forEach(translateItem);
  }

  globalThis.__duapiTranslateMenu = translateMenu;
  if (!globalThis.__duapiMenuHooked && typeof Menu.setApplicationMenu === 'function') {
    var origSet = Menu.setApplicationMenu.bind(Menu);
    Menu.setApplicationMenu = function (menu) {
      try {
        if (typeof globalThis.__duapiTranslateMenu === 'function') {
          globalThis.__duapiTranslateMenu(menu);
        }
      } catch (_) {}
      return origSet(menu);
    };
    globalThis.__duapiMenuHooked = true;
  }

  var activeMenu = Menu.getApplicationMenu();
  if (activeMenu) {
    translateMenu(activeMenu);
    Menu.setApplicationMenu(activeMenu);
  }

  return JSON.stringify({
    status: (!activeMenu || inspectedCount === 0) ? 'skipped' : (missed.length > 0 ? 'partial' : 'ok'),
    changed: translatedCount,
    inspected: inspectedCount,
    untranslatedCount: missed.length,
    topLabels: activeMenu && activeMenu.items ? activeMenu.items.map(function (i) { return i.label; }) : []
  });
})();
