import Foundation

enum ScriptAssets {
    private static func jsonLiteral(_ value: String) -> String {
        guard let data = try? JSONSerialization.data(withJSONObject: [value], options: []),
              let str = String(data: data, encoding: .utf8),
              str.count >= 2 else {
            return "\"zh-CN\""
        }
        return String(str.dropFirst().dropLast())
    }

    static func buildI18nBootstrapScript(locale: String) -> String {
        let loc = jsonLiteral(locale)
        return """
        (function () {
          var TARGET_CONFIG_ID = '72216192';
          var TARGET_LOCALE = \(loc);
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
            try { Object.defineProperty(cfg, '__duapiPatchedCfg', { value: true, configurable: true }); } catch (_) {}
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

          try {
            if (typeof globalThis.__STATSIG__ === 'undefined') {
              var backing = undefined;
              Object.defineProperty(globalThis, '__STATSIG__', {
                configurable: true,
                enumerable: true,
                get: function () { return backing; },
                set: function (val) {
                  backing = val;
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
        """
    }

    static func buildApplyLocaleScript(locale: String) -> String {
        let loc = jsonLiteral(locale)
        return """
        (async function () {
          var locale = \(loc);
          var deadline = Date.now() + 8000;
          while ((!window.electronBridge || typeof window.electronBridge.sendMessageFromView !== 'function') && Date.now() < deadline) {
            await new Promise(function (resolve) { window.setTimeout(resolve, 100); });
          }

          var bridge = window.electronBridge;
          if (!bridge || typeof bridge.sendMessageFromView !== 'function') {
            return JSON.stringify({ status: 'partial', reason: 'electron-bridge-unavailable', locale: locale });
          }

          var reqId = 'duapi-codex-zh-mac-' + Date.now() + '-' + Math.random().toString(16).slice(2);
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
        """
    }

    static func buildRendererProbeScript() -> String {
        return """
        (function () {
          try {
            return JSON.stringify({
              probe: true,
              href: String((location && location.href) || ''),
              hasBridge: !!(window.electronBridge && typeof window.electronBridge.sendMessageFromView === 'function'),
              hasBody: !!(document && document.body)
            });
          } catch (e) {
            return JSON.stringify({ probe: false, error: String(e) });
          }
        })();
        """
    }

    static func buildVerifyLocaleScript(expectedLocale: String) -> String {
        let loc = jsonLiteral(expectedLocale)
        return """
        (function () {
          var requested = \(loc);
          var txt = (document && document.body && document.body.innerText) ? document.body.innerText : '';
          var zhMarkers = ['设置','新建','对话','项目','终端','文件','搜索','技能','自动化','工作树','提交','发送','模型','偏好','历史'];
          var enMarkers = ['Settings','New chat','Projects','Terminal','Threads','Skills','Automations','Worktrees','Send','Models'];
          var zhHits = 0;
          for (var i = 0; i < zhMarkers.length; i++) { if (txt.indexOf(zhMarkers[i]) !== -1) zhHits++; }
          var enHits = 0;
          for (var j = 0; j < enMarkers.length; j++) { if (txt.indexOf(enMarkers[j]) !== -1) enHits++; }
          var state = window.__duapiCodexZhState || {};
          var expectsZh = requested.toLowerCase().indexOf('zh') === 0;
          var ok = expectsZh ? (zhHits >= 2) : (enHits >= 2);
          return JSON.stringify({
            ok: ok,
            navigatorLanguage: navigator.language || '',
            documentLang: (document && document.documentElement && document.documentElement.lang) || '',
            zhHits: zhHits,
            enHits: enHits,
            patchedClients: state.patchedClients || 0,
            patchedConfigs: state.patchedConfigs || 0
          });
        })();
        """
    }

    static func buildMenuPatchScript() -> String {
        return """
        (function () {
          var dict = \(macOSMenuDictionaryJSON);
          var electronMod = null;
          function tryLoad(fn) { try { return fn() || null; } catch (_) { return null; } }
          if (typeof require === 'function') electronMod = tryLoad(function () { return require('electron'); });
          if (!electronMod && typeof process !== 'undefined' && process.mainModule && process.mainModule.require) {
            electronMod = tryLoad(function () { return process.mainModule.require('electron'); });
          }
          if (!electronMod && typeof process !== 'undefined' && typeof process.getBuiltinModule === 'function') {
            electronMod = tryLoad(function () { return process.getBuiltinModule('electron'); });
          }
          if (!electronMod && typeof process !== 'undefined' && typeof process.getBuiltinModule === 'function') {
            electronMod = tryLoad(function () {
              var Module = process.getBuiltinModule('module');
              return Module.createRequire(process.cwd() + '/duapi-codex-zh.cjs')('electron');
            });
          }
          if (!electronMod || !electronMod.Menu) {
            return JSON.stringify({ status: 'skipped', reason: 'electron-menu-unavailable', changed: 0 });
          }

          var Menu = electronMod.Menu;
          var changed = 0;
          var inspected = 0;

          function matchDynamic(label) {
            var m1 = /^Go to Chat (\\d+)$/.exec(label);
            if (m1) return '转到对话 ' + m1[1];
            var m2 = /^About (.+)$/.exec(label);
            if (m2) return '关于 ' + m2[1];
            var m3 = /^Hide (.+)$/.exec(label);
            if (m3) return '隐藏 ' + m3[1];
            var m4 = /^Quit (.+)$/.exec(label);
            if (m4) return '退出 ' + m4[1];
            return null;
          }

          function translateItem(item) {
            if (!item) return;
            var raw = item.label || '';
            if (raw) {
              inspected += 1;
              var hit = Object.prototype.hasOwnProperty.call(dict, raw) ? dict[raw] : matchDynamic(raw);
              if (hit) {
                item.label = hit;
                changed += 1;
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

          var active = Menu.getApplicationMenu();
          if (active) {
            translateMenu(active);
            Menu.setApplicationMenu(active);
          }

          return JSON.stringify({
            status: (!active || inspected === 0) ? 'skipped' : 'ok',
            changed: changed,
            inspected: inspected
          });
        })();
        """
    }

    private static let macOSMenuDictionaryJSON = """
    {
      "File": "文件",
      "Edit": "编辑",
      "View": "视图",
      "Window": "窗口",
      "Help": "帮助",
      "Browser": "浏览器",
      "Services": "服务",
      "Hide Codex": "隐藏 Codex",
      "Hide ChatGPT": "隐藏 ChatGPT",
      "Hide Others": "隐藏其他应用",
      "Show All": "全部显示",
      "Quit Codex": "退出 Codex",
      "Quit ChatGPT": "退出 ChatGPT",
      "Bring All to Front": "前置全部窗口",
      "Enter Full Screen": "进入全屏",
      "Toggle Full Screen": "切换全屏",
      "Close Window": "关闭窗口",
      "Close": "关闭",
      "Close Tab": "关闭标签页",
      "Minimize": "最小化",
      "Zoom": "缩放",
      "Zoom In": "放大",
      "Zoom Out": "缩小",
      "Actual Size": "实际大小",
      "Undo": "撤销",
      "Redo": "重做",
      "Cut": "剪切",
      "Copy": "复制",
      "Paste": "粘贴",
      "Paste and Match Style": "粘贴并匹配样式",
      "Delete": "删除",
      "Select All": "全选",
      "Substitutions": "替换",
      "Show Substitutions": "显示替换",
      "Smart Quotes": "智能引号",
      "Smart Dashes": "智能破折号",
      "Text Replacement": "文本替换",
      "Speech": "语音",
      "Start Speaking": "开始朗读",
      "Stop Speaking": "停止朗读",
      "New Window": "新建窗口",
      "New Chat": "新建对话",
      "New standalone chat": "新建独立对话",
      "New Standalone Chat": "新建独立对话",
      "Quick Chat": "快速对话",
      "Open Folder...": "打开文件夹...",
      "Open Folder…": "打开文件夹...",
      "Settings...": "设置...",
      "Settings…": "设置...",
      "About Codex": "关于 Codex",
      "About ChatGPT": "关于 ChatGPT",
      "Check for Updates...": "检查更新...",
      "Check for Updates…": "检查更新...",
      "Log Out": "退出登录",
      "Reload": "重新加载",
      "Force Reload": "强制重新加载",
      "Reload Window": "重新加载窗口",
      "Toggle Developer Tools": "切换开发者工具",
      "Toggle Sidebar": "切换侧边栏",
      "Toggle File Tree": "切换文件树",
      "Toggle Bottom Panel": "切换底部面板",
      "Toggle Pinned Summary": "切换置顶摘要",
      "Toggle Browser Panel": "切换浏览器面板",
      "Toggle Review Panel": "切换审查面板",
      "Open Terminal": "打开终端",
      "Open Browser Tab": "打开浏览器标签页",
      "Focus Browser Address Bar": "聚焦浏览器地址栏",
      "Reload Browser Page": "重新加载浏览器页面",
      "Force Reload Browser Page": "强制重新加载浏览器页面",
      "Browser Back": "浏览器后退",
      "Browser Forward": "浏览器前进",
      "Find": "查找",
      "Find Next": "查找下一个",
      "Find Previous": "查找上一个",
      "Back": "后退",
      "Forward": "前进",
      "Previous Chat": "上一个对话",
      "Next Chat": "下一个对话",
      "Rename chat": "重命名对话",
      "Archive chat": "归档对话",
      "Open command menu": "打开命令菜单",
      "Search Chats...": "搜索对话...",
      "Search Chats…": "搜索对话...",
      "Search Files...": "搜索文件...",
      "Search Files…": "搜索文件...",
      "Pin/unpin chat": "置顶/取消置顶对话",
      "Copy working directory": "复制工作目录",
      "Copy session id": "复制会话 ID",
      "Copy deeplink": "复制直达链接",
      "Copy conversation path": "复制对话路径",
      "Keyboard Shortcuts": "键盘快捷键",
      "Process Manager": "进程管理器",
      "Codex Documentation": "Codex 文档",
      "Documentation": "文档",
      "What's new": "更新内容",
      "What's New": "更新内容",
      "Automations": "自动化",
      "Local Environments": "本地环境",
      "Worktrees": "工作树",
      "Skills": "技能",
      "Model Context Protocol": "模型上下文协议",
      "Troubleshooting": "故障排查",
      "System Status": "系统状态",
      "Send Feedback": "发送反馈",
      "Start Performance Trace": "开始性能跟踪"
    }
    """
}
