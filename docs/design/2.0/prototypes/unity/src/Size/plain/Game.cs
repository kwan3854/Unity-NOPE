// "No library": exceptions, try/catch, bool TryX(out), UniTask. This is the baseline of the code-size comparison.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace SizeGame
{
    public static class Game
    {
        public const string Style = "plain C# + UniTask";

        private sealed class InvalidProfileException : Exception { }
        private sealed class WalletFullException : Exception { }
        private sealed class MissingAssetException : Exception { }

        public static async UniTask<string> Boot(string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
        {
            try
            {
                string json;
                if (File.Exists(savePath))
                {
                    json = File.ReadAllText(savePath);
                }
                else
                {
                    using (UnityWebRequest request = UnityWebRequest.Get(defaultsUrl))
                    {
                        await request.SendWebRequest().WithCancellation(ct);
                        json = request.downloadHandler.text;
                    }
                }

                Profile profile = JsonUtility.FromJson<Profile>(json);
                if (profile == null) return Ui.Corrupt;
                if (string.IsNullOrEmpty(profile.name) || profile.level < 1 || profile.level > 100) throw new InvalidProfileException();

                var asset = await Resources.LoadAsync<TextAsset>(icon).WithCancellation(ct) as TextAsset;
                if (asset == null) throw new MissingAssetException();

                int fps = settings.TryGetValue("fps", out string text) && int.TryParse(text, out int parsed) ? parsed : Ui.DefaultFps;

                if (profile.gold + 100 > Ui.MaxGold) throw new WalletFullException();
                profile.gold += 100;
                File.WriteAllText(savePath, JsonUtility.ToJson(profile));
                return Ui.Welcome(profile, fps, asset.text.Length);
            }
            catch (UnityWebRequestException)
            {
                return Ui.Offline;
            }
            catch (ArgumentException)
            {
                return Ui.Corrupt; // JsonUtility reports a syntax error as ArgumentException
            }
            catch (InvalidProfileException)
            {
                return Ui.Invalid;
            }
            catch (MissingAssetException)
            {
                return Ui.MissingAsset;
            }
            catch (WalletFullException)
            {
                return Ui.WalletFull;
            }
            catch (IOException)
            {
                return Ui.Unexpected;
            }
        }
    }
}
