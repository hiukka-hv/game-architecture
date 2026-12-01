using System.Collections.Generic;
using UnityEditor;

namespace UnityLiveBridge.Editor
{
    [FilePath("UserSettings/UnityLiveBridgeSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class BridgeSettings : ScriptableSingleton<BridgeSettings>
    {
        public bool enabled;
        public bool autoSetup;
        public bool directApply = true;
        public bool allowEditorControls = true;
        public List<string> readRoots = new List<string>();
        public List<string> writeRoots = new List<string>();
        public List<string> allowedMenus = new List<string>();
        public int connectionTimeoutSeconds = 15;
        public int downloadTimeoutSeconds = 180;
        public int tunnelStartupTimeoutSeconds = 65;
        public int downloadAttempts = 3;
        public int reconnectAttempts = 3;
        public int ConnectionTimeout { get { return System.Math.Max(1, System.Math.Min(120, connectionTimeoutSeconds)); } }
        public int DownloadTimeout { get { return System.Math.Max(10, System.Math.Min(600, downloadTimeoutSeconds)); } }
        public int TunnelStartupTimeout { get { return System.Math.Max(10, System.Math.Min(300, tunnelStartupTimeoutSeconds)); } }
        public int DownloadAttempts { get { return System.Math.Max(1, System.Math.Min(10, downloadAttempts)); } }
        public int ReconnectAttempts { get { return System.Math.Max(0, System.Math.Min(10, reconnectAttempts)); } }
        public int mcpPort = 8765;
        public string publicBaseUrl = "";
        public bool useFixedEndpoint;
        public bool manageNgrok;
        public string ngrokExecutable = "";
        public string fixedBaseUrl = "";
        public int fixedLocalPort = 8766;
        public string previousPublicBaseUrl = "";
        public string endpointChangedUtc = "";
        public string acknowledgedEndpointHash = "";
        public void Persist() { Save(true); }
    }
}
