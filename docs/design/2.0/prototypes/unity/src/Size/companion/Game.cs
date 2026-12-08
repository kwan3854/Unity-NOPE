// Direction "Companion": CSharpFunctionalExtensions 3.7.0 owns Result and Maybe; NOPE adds the Error struct, the
// cancellation-safe Try and the Unity helpers. Control flow is CFE's own TryGetValue(out T, out E).
// The prototype bridge has one adapter (CfeJson); file, network and asset access go through UnityResult.Try here,
// which is what a project would write for an operation the bridge does not cover.
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CSharpFunctionalExtensions;
using Cysharp.Threading.Tasks;
using NopeCompanion;
using UnityEngine;
using UnityEngine.Networking;
using Error = NOPE.Error;
using ErrorKind = NOPE.ErrorKind;

namespace SizeGame
{
    public static class Game
    {
        public const string Style = "Companion (CFE Result and Maybe + NOPE bridge)";

        public static async UniTask<string> Boot(string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
        {
            Result<string, Error> result = await BootCore(savePath, defaultsUrl, settings, icon, ct);
            if (result.TryGetValue(out string welcome, out Error error)) return welcome;
            if (error.Is("wallet.full")) return Ui.WalletFull;
            switch (error.Kind)
            {
                case ErrorKind.Unavailable: return Ui.Offline;
                case ErrorKind.Corrupt: return Ui.Corrupt;
                case ErrorKind.Invalid: return Ui.Invalid;
                case ErrorKind.NotFound: return Ui.MissingAsset;
                default: return Ui.Unexpected;
            }
        }

        private static async UniTask<Result<string, Error>> BootCore(string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
        {
            string json;
            Error error;
            if (File.Exists(savePath))
            {
                if (!UnityResult.Try(savePath, static path => File.ReadAllText(path)).TryGetValue(out json, out error)) return error;
            }
            else
            {
                if (!(await Download(defaultsUrl, ct)).TryGetValue(out json, out error)) return error;
            }

            if (!CfeJson.Parse<Profile>(json).TryGetValue(out Profile profile, out error)) return error;
            if (!Validate(profile).TryGetValue(out profile, out error)) return error;

            var asset = await Resources.LoadAsync<TextAsset>(icon).WithCancellation(ct) as TextAsset;
            if (asset == null) return Error.New("asset.not_found", icon, ErrorKind.NotFound);

            int fps = TargetFps(settings).GetValueOrDefault(Ui.DefaultFps);

            if (profile.gold + 100 > Ui.MaxGold) return Error.New("wallet.full", null, ErrorKind.Conflict);
            profile.gold += 100;
            if (UnityResult.Try((savePath, profile), static x => { File.WriteAllText(x.savePath, JsonUtility.ToJson(x.profile)); return true; }).TryGetError(out error)) return error;
            return Result.Success<string, Error>(Ui.Welcome(profile, fps, asset.text.Length));
        }

        private static async UniTask<Result<string, Error>> Download(string url, CancellationToken ct)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                try
                {
                    await request.SendWebRequest().WithCancellation(ct);
                }
                catch (UnityWebRequestException e)
                {
                    return Error.New("http.connection", e.Message, ErrorKind.Unavailable);
                }
                return Result.Success<string, Error>(request.downloadHandler.text);
            }
        }

        private static Result<Profile, Error> Validate(Profile profile)
        {
            if (string.IsNullOrEmpty(profile.name)) return Error.New("profile.name_empty", null, ErrorKind.Invalid);
            if (profile.level < 1 || profile.level > 100) return Error.New("profile.level_range", null, ErrorKind.Invalid);
            return Result.Success<Profile, Error>(profile);
        }

        private static Maybe<int> TargetFps(IReadOnlyDictionary<string, string> settings)
            => settings.TryGetValue("fps", out string text) && int.TryParse(text, out int parsed) ? Maybe<int>.From(parsed) : Maybe<int>.None;
    }
}
