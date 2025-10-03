using ExileCore2;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TabletHighlight {
    internal class Logger {
        internal static DebugSettings DebugSettings = TabletHighlight.Instance.Settings.DebugSettings;
        internal static void Log(string msg) {
            if (DebugSettings.ShowDebug)
                DebugWindow.LogMsg(msg);
        }
        internal static void Log(string msg, int time) {
            if (DebugSettings.ShowDebug)
                DebugWindow.LogMsg(msg, time);
        }
        internal static void LogError(string msg) {
            if (DebugSettings.ShowDebug)
                DebugWindow.LogError(msg);
        }
        internal static void LogError(string msg, int time) {
            if (DebugSettings.ShowDebug)
                DebugWindow.LogError(msg, time);
        }
    }
}
