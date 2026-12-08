// Direction "Guard": the prototype's own Result, Error and Maybe, Unity operations that return values, and the
// TryGetValue guard as the only control-flow idiom.
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE;
using NOPE.Unity;
using UnityEngine;

namespace SizeGame
{
    public static class Game
    {
        public const string Style = "Guard (own Result, Error, Maybe + Unity adapters)";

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
            Result<string, Error> saved = SaveFiles.ReadText(savePath);
            if (!saved.TryGetValue(out string json, out Error error))
            {
                if (error.Kind != ErrorKind.NotFound) return error;
                if (!(await Http.GetText(defaultsUrl, ct)).TryGetValue(out json, out error)) return error;
            }

            if (!Json.Parse<Profile>(json).TryGetValue(out Profile profile, out error)) return error;
            if (!Validate(profile).TryGetValue(out profile, out error)) return error;
            if (!(await Assets.Load<TextAsset>(icon, ct)).TryGetValue(out TextAsset asset, out error)) return error;

            int fps = TargetFps(settings).GetValueOr(Ui.DefaultFps);

            if (profile.gold + 100 > Ui.MaxGold) return Error.New("wallet.full", null, ErrorKind.Conflict);
            profile.gold += 100;
            if (!SaveFiles.WriteText(savePath, JsonUtility.ToJson(profile)).TryGetValue(out _, out error)) return error;
            return Ui.Welcome(profile, fps, asset.text.Length);
        }

        private static Result<Profile, Error> Validate(Profile profile)
        {
            if (string.IsNullOrEmpty(profile.name)) return Error.New("profile.name_empty", null, ErrorKind.Invalid);
            if (profile.level < 1 || profile.level > 100) return Error.New("profile.level_range", null, ErrorKind.Invalid);
            return profile;
        }

        private static Maybe<int> TargetFps(IReadOnlyDictionary<string, string> settings)
            => settings.TryGetValue("fps", out string text) && int.TryParse(text, out int parsed) ? parsed : Maybe<int>.None;
    }
}
