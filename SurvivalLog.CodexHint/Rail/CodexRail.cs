using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SurvivalLog.CodexHint.Game;
using UnityEngine;

namespace SurvivalLog.CodexHint.Rail;

/// <summary>WebView 通道（主动通知桥模式）：Root 帧 bootstrap 幂等注入 + vuplex.postMessage
/// 握手/数据送达回执 + plan 全量推送 + 选中态推送。全部 C#→JS ExecuteJavaScript 显式走双参传 null
/// （type 15），彻底消除 type 16 并发竞争。
/// 选中态：GetStateByUI(Il2CppType.From(typeof(WebUI_Codex))) → State_Web_Codex。</summary>
internal static class CodexRail
{
    private const float PlanRetryCooldownSec = 3f;
    private static readonly ConcurrentQueue<string> _bridgeInbox = new();
    private static IntPtr _lastWebPtr;
    private static string _bootstrap;
    private static string _setDataJs;
    private static bool _alive;          // 握手/探活确认（WebView 重建或 Root 重载复位重注）
    private static bool _planPushed;     // 本次存活期 plan 已确认送达
    private static float _lastPlanPushAt = -10f;
    private static string _lastSel = ""; // 上次选中键（变化才推）
    private static bool _selLogged;      // 选中态通道就绪日志（一次）
    private static readonly HashSet<string> _warned = new();
    private static Il2CppSystem.Action<string> _probeCb; // 降级探活回执
    private static bool _consoleHooked;
    private static readonly HashSet<string> _consoleSeen = new();

    internal static void EnqueueBridgeMessage(string msg)
    {
        if (!string.IsNullOrEmpty(msg)) _bridgeInbox.Enqueue(msg);
    }

    /// <summary>0.05s 轮询选中态与桥回收：确保点击未解锁条目及握手回执立即生效，不干等 1s 周期。</summary>
    public static void TickSelection()
    {
        try
        {
            var web = GetWebView();
            CheckWebViewLifecycle(web);
            DrainBridgeInbox();
            if (!CodexData.IsBuilt || web == null || !_alive) return;
            if (!_planPushed) TryPushPlan(web);
            if (_planPushed) PushSelectionIfChanged(web);
        }
        catch (Exception e)
        {
            WarnOnce("selTick", "sel tick: " + e.Message);
        }
    }

    /// <summary>Ticker 每秒调；plan 就绪后开始工作。</summary>
    public static void Tick()
    {
        try
        {
            var web = GetWebView();
            CheckWebViewLifecycle(web);
            DrainBridgeInbox();
            if (!CodexData.IsBuilt || web == null) return;

            HookConsole(web);
            InjectBootstrap(web);
            if (!CodexBridge.Installed) Probe(web);
            if (!_alive) return;

            TryPushPlan(web);
            if (_planPushed) PushSelectionIfChanged(web);
        }
        catch (Exception e)
        {
            WarnOnce("tick", "rail tick: " + e.Message);
        }
    }

    private static void CheckWebViewLifecycle(Vuplex.WebView.IWebView web)
    {
        IntPtr ptr = web != null ? web.Pointer : IntPtr.Zero;
        if (ptr == _lastWebPtr) return;
        _lastWebPtr = ptr;
        _consoleHooked = false;
        _alive = false;
        _planPushed = false;
        _lastSel = "";
        _lastPlanPushAt = -10f;
    }

    private static void DrainBridgeInbox()
    {
        while (_bridgeInbox.TryDequeue(out var msg))
        {
            if (msg == "reload")
            {
                // Root 重载发生在同一 WebView 实例内，保留 _consoleHooked 避免重复订阅控制台事件
                _alive = false;
                _planPushed = false;
                _lastSel = "";
                _lastPlanPushAt = -10f;
                continue;
            }
            if (msg == "ready")
            {
                if (!_alive)
                    CodexHintPlugin.Log?.LogInfo("[CodexHint] bootstrap 主动握手确认（__CODEXHINT__ 就绪）");
                _alive = true;
                continue;
            }
            if (msg == "data_ok")
            {
                if (!_planPushed)
                {
                    _planPushed = true;
                    _lastSel = "";
                    CodexHintPlugin.Log?.LogInfo("[CodexHint] plan 已确认送达 WebView (data_ok)");
                }
            }
        }
    }

    private static void TryPushPlan(Vuplex.WebView.IWebView web)
    {
        if (_planPushed || !_alive || !CodexData.IsBuilt) return;
        _setDataJs ??= "window.__CODEXHINT__&&window.__CODEXHINT__.setData(" + JsStr(CodexData.PlanJson) + ")";
        if (CodexBridge.Installed)
        {
            float now = Time.unscaledTime;
            if (now - _lastPlanPushAt < PlanRetryCooldownSec) return;
            _lastPlanPushAt = now;
            Exec(web, _setDataJs);
            return;
        }

        Exec(web, _setDataJs);
        _planPushed = true;
        CodexHintPlugin.Log?.LogInfo("[CodexHint] plan 已推送 WebView");
    }

    internal static Vuplex.WebView.IWebView GetWebView()
    {
        try
        {
            if (!GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.IsInstanceCreated)
                return null;
            var rus = GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.Instance;
            var layer = rus?.GetWebUILayer();
            return layer?.canvasWebViewPrefab?.WebView;
        }
        catch { return null; }
    }

    private static void InjectBootstrap(Vuplex.WebView.IWebView web)
    {
        if (_alive) return; // 存活期不重注（WebView 重建或 Root 重载才复位重注）
        _bootstrap ??= ReadResource("SurvivalLog.CodexHint.Rail.codexhint.page.js");
        if (string.IsNullOrEmpty(_bootstrap)) return;
        if (CodexBridge.Installed)
        {
            Exec(web, "window.__CH_BRIDGE__=1;if(!window.__CODEXHINT__){" + _bootstrap + "}if(window.__CODEXHINT__){window.__CODEXHINT__.errCount=0;window.__CODEXHINT__.stopped=false;if(window.__CODEXHINT__._notifyReady)window.__CODEXHINT__._notifyReady();}");
            return;
        }
        Exec(web, "if(!window.__CODEXHINT__){" + _bootstrap + "}if(window.__CODEXHINT__){window.__CODEXHINT__.errCount=0;window.__CODEXHINT__.stopped=false;}");
    }

    private static void Probe(Vuplex.WebView.IWebView web)
    {
        if (_probeCb == null)
            _probeCb = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<string>>(
                new Action<string>(v =>
                {
                    var wasAlive = _alive;
                    _alive = v == "ok";
                    if (_alive && !wasAlive)
                        CodexHintPlugin.Log?.LogInfo("[CodexHint] bootstrap 探活确认（__CODEXHINT__ 就绪）");
                    if (!_alive && wasAlive)
                    {
                        _planPushed = false; // WebView 重建：下次存活重推
                        _lastSel = "";
                        CodexHintPlugin.Log?.LogInfo("[CodexHint] 探活复位（WebView 重建），待重注重推");
                    }
                }));
        web.ExecuteJavaScript("window.__CODEXHINT__?window.__CODEXHINT__.probe():'0'", _probeCb);
    }

    private static void PushSelectionIfChanged(Vuplex.WebView.IWebView web)
    {
        var sel = ReadCodexSelection();
        if (sel == null)
        {
            if (_lastSel != "") _lastSel = "";
            WarnOnce("selNull", "选中态读取为 null（State_Web_Codex 不可得，面板不会渲染）");
            return;
        }
        if (sel.Value.cat <= 0 || sel.Value.sid <= 0)
        {
            if (_lastSel != "")
            {
                _lastSel = "";
                Exec(web, "window.__CODEXHINT__.setSelection(0,0)");
            }
            return;
        }
        var key = sel.Value.cat + ":" + sel.Value.sid;
        if (key == _lastSel) return;
        _lastSel = key;
        if (!_selLogged)
        {
            _selLogged = true;
            CodexHintPlugin.Log?.LogInfo($"[CodexHint] 选中态通道就绪（首个 {key}）");
        }
        Exec(web, $"window.__CODEXHINT__.setSelection({sel.Value.cat},{sel.Value.sid})");
    }

    /// <summary>游戏 Redux 选中态（RailCommands.cs 同款：Il2CppType.From + TryCast）。
    /// 直接读 TabList[CurrentTab].CategoryId（防空页签隐藏导致页签索引前移错位）；Mod 页签与已解锁条目返回 (0,0)。</summary>
    private static (int cat, int sid)? ReadCodexSelection()
    {
        try
        {
            if (!GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.IsInstanceCreated)
                return null;
            var rus = GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.Instance;
            if (rus == null) return null;
            var state = rus.GetStateByUI(Il2CppType.From(typeof(GameCore.HotUpdate.ReduxUI.WebUI_Codex)));
            var codex = state?.TryCast<GameCore.HotUpdate.ReduxUI.State_Web_Codex>();
            if (codex == null || codex.CurrentTab == null || codex.SelectedSourceId == null) return null;
            var tabIdx = codex.CurrentTab.Value;
            var sid = codex.SelectedSourceId.Value;
            var entries = codex.EntryList;
            if (sid > 0 && entries != null)
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    if (e != null && e.SourceId != null && e.SourceId.Value == sid)
                    {
                        if (e.IsUnlocked != null && e.IsUnlocked.Value) return (0, 0);
                        break;
                    }
                }
            }
            var tabs = codex.TabList;
            if (tabs != null && tabIdx >= 0 && tabIdx < tabs.Count)
            {
                var tab = tabs[tabIdx];
                if (tab != null && tab.IsMod != null && tab.IsMod.Value) return (0, 0);
                if (tab != null && tab.CategoryId > 0) return (tab.CategoryId, sid);
            }
            return (tabIdx + 1, sid);
        }
        catch (Exception e) { WarnOnce("selRead", "选中态读取异常: " + e.Message); return null; }
    }

    /// <summary>WebView 控制台转发（RailUi.HookConsole 同款；事件以 add_X 暴露，
    /// 泛型委托须转 Action<Il2CppSystem.Object, T>）——JS 遥测/异常进 BepInEx 日志。</summary>
    private static void HookConsole(Vuplex.WebView.IWebView web)
    {
        if (_consoleHooked || web == null) return;
        try
        {
            var handler = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<
                Il2CppSystem.EventHandler<Vuplex.WebView.ConsoleMessageEventArgs>>(
                new Action<Il2CppSystem.Object, Vuplex.WebView.ConsoleMessageEventArgs>(
                    (s, e) => OnConsoleMessage(e)));
            web.add_ConsoleMessageLogged(handler);
            _consoleHooked = true;
            CodexHintPlugin.Log?.LogInfo("[CodexHint] WebView 控制台转发已挂");
        }
        catch (Exception e)
        {
            _consoleHooked = true; /* 挂不上不重试 */
            WarnOnce("consoleHook", "控制台转发挂载失败: " + e.Message);
        }
    }

    private static void OnConsoleMessage(Vuplex.WebView.ConsoleMessageEventArgs e)
    {
        try
        {
            var msg = e?.Message;
            if (string.IsNullOrEmpty(msg) || !msg.Contains("[CodexHint]")) return; // 只看自家遥测，免刷屏
            string lvl;
            try { lvl = e.Level.ToString(); } catch { lvl = "?"; }
            var key = lvl + "|" + (msg.Length > 150 ? msg.Substring(0, 150) : msg);
            if (_consoleSeen.Count > 400) _consoleSeen.Clear();
            if (!_consoleSeen.Add(key)) return;
            CodexHintPlugin.Log?.LogInfo($"[CodexHint][JS:{lvl}] {msg}");
        }
        catch { }
    }

    private static void WarnOnce(string key, string text)
    {
        if (_warned.Add(key)) CodexHintPlugin.Log?.LogWarning("[CodexHint] " + text);
    }

    private static void Exec(Vuplex.WebView.IWebView web, string js)
    {
        if (web == null) return;
        try { web.ExecuteJavaScript(js, null); }
        catch (Exception e) { WarnOnce("exec", "ExecuteJavaScript 异常: " + e.Message); }
    }

    private static string ReadResource(string name)
    {
        var asm = System.Reflection.Assembly.GetExecutingAssembly();
        using var s = asm.GetManifestResourceStream(name);
        if (s == null) { WarnOnce("res", "内嵌资源缺失: " + name); return ""; }
        using var r = new System.IO.StreamReader(s, System.Text.Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>JSON 文本 → JS 字符串字面量（含引号/换行/反斜杠转义）。</summary>
    private static string JsStr(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"")
        .Replace("\n", "\\n").Replace("\r", "") + "\"";
}
