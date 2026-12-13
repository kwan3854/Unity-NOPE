// The adapters' check of the stripped players (#224; Opus N8 of #222). NOPE's Unity adapters are compiled into every
// size player (NOPE.Runtime.asmdef's versionDefines; the size projects hold the modules jsonserialize and
// unitywebrequest), but no row of the catalogue calls them. Here the players of the configuration full run each once,
// with NOPE as a game installs it and a link.xml that never names it:
// - NopeJson on a [Serializable] class;
// - NopeWebRequest on UniTask and on Awaitable, over a file:// URL and a refused loopback port (no network), each
//   chained into NopeJson with Bind and Map.
// This is not a row of catalogue.json: the adapters have no CFE counterpart, and a request completes over real frames,
// not within one call of the harness's driver. The player's -headToHeadMode adapters (Player/HeadToHeadPlayer.cs) runs
// it, frames running while a request waits. Each check writes "id<TAB>value"; tools/headtohead.py ADAPTER_CHECKS holds
// what each must return (an error's kind, never its message, which is Unity's).
// Players only: H2H_ADAPTERS, set through H2HAdapters in Variants/HeadToHead.targets, for the configuration full.
#if H2H_ADAPTERS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using NOPE.Runtime.Core.Result;
using NOPE.Runtime.UnityKit;
using UnityEngine;

namespace NOPE.HeadToHead
{
    public static class Adapters
    {
        /// <summary>The file the requests read: 44 bytes of UTF-8, no byte order mark.</summary>
        public const string Json = "{\"level\":7,\"weapon\":\"sword\",\"slots\":[3,1,4]}";

        /// <summary>What JsonUtility fills: public fields of a [Serializable] class.</summary>
        [Serializable]
        public sealed class Loadout
        {
            public int level;
            public string weapon;
            public int[] slots;
        }

        public static IEnumerator Run(List<string> lines)
        {
            lines.Add("json.from\t" + Text(NopeJson.FromJson<Loadout>(Json).Map(l => Describe(l))));
            var kept = new Loadout { level = 2, weapon = "axe", slots = new int[0] };
            lines.Add("json.overwrite\t" + Text(NopeJson.FromJsonOverwrite("{\"weapon\":\"bow\"}", kept).Map(l => Describe(l))));
            lines.Add("json.empty\t" + Text(NopeJson.FromJson<Loadout>(" ").Map(l => Describe(l))));
            lines.Add("json.invalid\t" + Text(NopeJson.FromJson<Loadout>("{\"level\":").Map(l => Describe(l))));

            var path = Path.Combine(Application.temporaryCachePath, "nope-224-adapters-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, Json);
            try
            {
                var url = new Uri(path).AbsoluteUri;
                var refused = ClosedPortUrl();

                var text = NopeWebRequest.GetTextUniTask(url).Bind(json => NopeJson.FromJson<Loadout>(json)).Map(l => Describe(l)).GetAwaiter();
                while (!text.IsCompleted) yield return null;
                lines.Add("web.text.unitask\t" + Text(text.GetResult()));

                var bytes = NopeWebRequest.GetBytesUniTask(url).Map(b => Count(b)).GetAwaiter();
                while (!bytes.IsCompleted) yield return null;
                lines.Add("web.bytes.unitask\t" + Text(bytes.GetResult()));

                var down = NopeWebRequest.GetTextUniTask(refused).GetAwaiter();
                while (!down.IsCompleted) yield return null;
                lines.Add("web.refused.unitask\t" + Text(down.GetResult()));

                var awaitedText = NopeWebRequest.GetTextAwaitable(url).Bind(json => NopeJson.FromJson<Loadout>(json)).Map(l => Describe(l)).GetAwaiter();
                while (!awaitedText.IsCompleted) yield return null;
                lines.Add("web.text.awaitable\t" + Text(awaitedText.GetResult()));

                var awaitedBytes = NopeWebRequest.GetBytesAwaitable(url).Map(b => Count(b)).GetAwaiter();
                while (!awaitedBytes.IsCompleted) yield return null;
                lines.Add("web.bytes.awaitable\t" + Text(awaitedBytes.GetResult()));

                var awaitedDown = NopeWebRequest.GetTextAwaitable(refused).GetAwaiter();
                while (!awaitedDown.IsCompleted) yield return null;
                lines.Add("web.refused.awaitable\t" + Text(awaitedDown.GetResult()));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string Describe(Loadout l)
        {
            var slots = l.slots == null || l.slots.Length == 0 ? "-" : string.Join(",", Array.ConvertAll(l.slots, s => s.ToString(CultureInfo.InvariantCulture)));
            return "level " + l.level.ToString(CultureInfo.InvariantCulture) + ", weapon " + l.weapon + ", slots " + slots;
        }

        private static string Count(byte[] b) => b.Length.ToString(CultureInfo.InvariantCulture) + " bytes";

        /// <summary>"ok " and the value, or the error's kind (its message is Unity's, and differs between versions).</summary>
        private static string Text(Result<string, NopeError> r) => r.IsSuccess ? "ok " + r.Value : r.Error.Kind.ToString();

        /// <summary>A loopback URL whose port nothing listens on (as the package's smoke tests' LoopbackServer.ClosedPortUrl).</summary>
        private static string ClosedPortUrl()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/nope";
        }
    }
}
#endif
