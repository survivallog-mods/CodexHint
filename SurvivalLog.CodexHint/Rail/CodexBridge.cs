using System;
using System.Collections.Generic;
using HarmonyLib;

namespace SurvivalLog.CodexHint.Rail;

/// <summary>
/// JS → C# 主动通知桥（Harmony Prefix on BaseWebView.HandleMessageEmitted）：
/// 接收 "__CODEXHINT__:" 握手（ready）与大数据送达确认（data_ok）及 Root 重载信号，
/// 消除 1s Probe 回调轮询；安装失败时自动降级回 Probe 轮询。
/// </summary>
internal static class CodexBridge
{
    private const string PrefixTag = "__CODEXHINT__:";
    private static bool _attempted;
    private static readonly HashSet<string> Warned = new();

    internal static bool Installed { get; private set; }

    internal static void Install()
    {
        if (_attempted) return;
        _attempted = true;
        try
        {
            var target = AccessTools.Method(
                typeof(Vuplex.WebView.Internal.BaseWebView),
                "HandleMessageEmitted",
                new[] { typeof(string) });
            if (target == null)
            {
                CodexHintPlugin.Log?.LogWarning("[CodexHint] HandleMessageEmitted 缺失，图鉴桥降级回轮询探活");
                return;
            }

            var h = new Harmony(CodexHintPlugin.Guid + ".bridge");
            h.Patch(target, prefix: new HarmonyMethod(typeof(CodexBridge), nameof(HandleMessagePrefix)));
            Installed = true;
            CodexHintPlugin.Log?.LogInfo("[CodexHint] 主动通知桥已挂（HandleMessageEmitted）：探活与送达确认改走 vuplex.postMessage，轮询清零");
        }
        catch (Exception e)
        {
            CodexHintPlugin.Log?.LogWarning("[CodexHint] 主动通知桥安装异常（降级回轮询探活）: " + e.Message);
        }
    }

    private static bool HandleMessagePrefix(string __0)
    {
        if (string.IsNullOrEmpty(__0)) return true;
        bool own = __0.StartsWith(PrefixTag, StringComparison.Ordinal);
        try
        {
            if (!own)
            {
                if (__0.Length >= 2 && __0[0] == '1' && __0[1] == '\x1E')
                    CodexRail.EnqueueBridgeMessage("reload");
                return true;
            }

            CodexRail.EnqueueBridgeMessage(__0.Substring(PrefixTag.Length));
            return false;
        }
        catch (Exception e)
        {
            if (Warned.Add("prefix"))
                CodexHintPlugin.Log?.LogWarning("[CodexHint] 主动通知桥处理异常: " + e.Message);
            return !own;
        }
    }
}
