// Direction "Railway": the same types and adapters as "Guard", composed as one fluent chain.
// The adapters return Awaitable and the chain is on UniTask, so each adapter call is wrapped (OnUniTask): a full
// Railway package would have to ship every combinator for both async types to make that wrapper unnecessary.
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE;
using NOPE.Railway;
using NOPE.Unity;
using UnityEngine;

namespace SizeGame
{
    public static class Game
    {
        public const string Style = "Railway (own types + fluent UniTask combinators)";

        private readonly struct Context
        {
            public readonly string SavePath, DefaultsUrl, Icon;
            public readonly IReadOnlyDictionary<string, string> Settings;
            public readonly CancellationToken Ct;

            public Context(string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
            {
                SavePath = savePath; DefaultsUrl = defaultsUrl; Settings = settings; Icon = icon; Ct = ct;
            }
        }

        public static UniTask<string> Boot(string savePath, string defaultsUrl, IReadOnlyDictionary<string, string> settings, string icon, CancellationToken ct)
        {
            var c = new Context(savePath, defaultsUrl, settings, icon, ct);
            return LoadText(c)
                .Bind(static json => Json.Parse<Profile>(json))
                .Bind(static profile => Validate(profile))
                .Bind(c, static (ctx, profile) => OnUniTask(Assets.Load<TextAsset>(ctx.Icon, ctx.Ct))
                    .Map(profile, static (p, asset) => (profile: p, iconChars: asset.text.Length)))
                .Ensure(static x => x.profile.gold + 100 <= Ui.MaxGold, Error.New("wallet.full", null, ErrorKind.Conflict))
                .Tap(static x => x.profile.gold += 100)
                .Bind(c, static (ctx, x) => SaveFiles.WriteText(ctx.SavePath, JsonUtility.ToJson(x.profile)).Map(x, static (kept, _) => kept))
                .Match(c, static (ctx, x) => Ui.Welcome(x.profile, TargetFps(ctx.Settings).GetValueOr(Ui.DefaultFps), x.iconChars), static (ctx, error) => ToUi(error));
        }

        private static UniTask<Result<string, Error>> LoadText(Context c)
        {
            Result<string, Error> saved = SaveFiles.ReadText(c.SavePath);
            if (saved.TryGetError(out Error error) && error.Kind == ErrorKind.NotFound)
                return OnUniTask(Http.GetText(c.DefaultsUrl, c.Ct));
            return UniTask.FromResult(saved);
        }

        private static async UniTask<Result<T, Error>> OnUniTask<T>(Awaitable<Result<T, Error>> awaitable) => await awaitable;

        private static string ToUi(Error error)
        {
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
