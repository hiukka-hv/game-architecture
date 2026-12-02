using System;
using System.Collections.ObjectModel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>
    /// Defines the serialized and provider-neutral value formats supported by
    /// Remote Config. Integer and Number both map to Firebase Number values.
    /// </summary>
    public enum RemoteConfigValueType
    {
        String = 0,
        Boolean = 1,
        Integer = 2,
        Number = 3,
        Json = 4
    }
}
