using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace DuApiCodexZh
{
    internal static class ScriptAssets
    {
        private const string I18nBootstrapRes = "i18n-bootstrap.js";
        private const string ApplyLocaleRes = "apply-locale.js";
        private const string MenuPatchRes = "menu-patch.js";
        private const string MenuDictRes = "menu-dict.json";

        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        public static string BuildI18nBootstrapScript(string locale)
        {
            string template = ReadEmbeddedText(I18nBootstrapRes);
            return template.Replace("__LOCALE_JSON__", Serializer.Serialize(locale ?? "zh-CN"));
        }

        public static string BuildApplyLocaleScript(string locale)
        {
            string template = ReadEmbeddedText(ApplyLocaleRes);
            return template.Replace("__LOCALE_JSON__", Serializer.Serialize(locale ?? "zh-CN"));
        }

        public static string BuildMenuPatchScript()
        {
            string template = ReadEmbeddedText(MenuPatchRes);
            string dictJson = ReadEmbeddedText(MenuDictRes);
            return template.Replace("__MENU_DICT_JSON__", dictJson);
        }

        public static string BuildRendererProbeScript()
        {
            return "(function(){try{return JSON.stringify({probe:true,href:String(location&&location.href||''),hasBridge:!!(window.electronBridge&&typeof window.electronBridge.sendMessageFromView==='function'),hasBody:!!(document&&document.body)});}catch(e){return JSON.stringify({probe:false,error:String(e)});}})()";
        }

        public static string BuildVerifyLocaleScript(string expectedLocale)
        {
            string locJson = Serializer.Serialize(expectedLocale ?? "zh-CN");
            return
                "(function(){" +
                "var requested=" + locJson + ";" +
                "var txt=(document&&document.body&&document.body.innerText)?document.body.innerText:'';" +
                "var zhMarkers=['设置','新建','对话','项目','终端','文件','搜索','技能','自动化','工作树','提交','发送','模型','偏好','历史'];" +
                "var enMarkers=['Settings','New chat','Projects','Terminal','Threads','Skills','Automations','Worktrees','Send','Models'];" +
                "var zhHits=0;for(var i=0;i<zhMarkers.length;i++){if(txt.indexOf(zhMarkers[i])!==-1)zhHits++;}" +
                "var enHits=0;for(var j=0;j<enMarkers.length;j++){if(txt.indexOf(enMarkers[j])!==-1)enHits++;}" +
                "var state=window.__duapiCodexZhState||{};" +
                "var expectsZh=requested.toLowerCase().indexOf('zh')===0;" +
                "var ok=expectsZh?(zhHits>=2):(enHits>=2);" +
                "return JSON.stringify({" +
                "ok:ok," +
                "navigatorLanguage:navigator.language||''," +
                "documentLang:(document&&document.documentElement&&document.documentElement.lang)||''," +
                "zhHits:zhHits," +
                "enHits:enHits," +
                "patchedClients:state.patchedClients||0," +
                "patchedConfigs:state.patchedConfigs||0," +
                "textLen:txt.length" +
                "});" +
                "})()";
        }

        private static string ReadEmbeddedText(string resourceName)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            Stream stream = asm.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                string[] allNames = asm.GetManifestResourceNames();
                for (int i = 0; i < allNames.Length; i++)
                {
                    if (allNames[i].EndsWith(resourceName, StringComparison.OrdinalIgnoreCase))
                    {
                        stream = asm.GetManifestResourceStream(allNames[i]);
                        break;
                    }
                }
            }
            if (stream == null)
            {
                throw new InvalidOperationException("Missing embedded script resource: " + resourceName);
            }
            using (stream)
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
