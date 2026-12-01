// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using System.Linq;
using Content.Server._NC.Fixers.Story;
using Content.Server.Administration;
using Content.Shared._NC.Fixers.Story;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._NC.Fixers.Commands;

/// <summary>
/// Shows or changes the story progress of a player's current character, for testing chapters without playing
/// the whole story: <c>ncstory user</c>, <c>ncstory user set story chapter</c>, <c>ncstory user reset story</c>,
/// <c>ncstory user flag name [off]</c>.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class NCStoryCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private NCStreetReputationSystem _reputation = default!;
    [Dependency] private NCStorylineSystem _stories = default!;

    public override string Command => "ncstory";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 1)
        {
            shell.WriteError(Loc.GetString("cmd-ncstory-error-args"));
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var session))
        {
            shell.WriteError(Loc.GetString("parse-session-fail", ("username", args[0])));
            return;
        }

        if (session.AttachedEntity is not { } entity || !_reputation.TryGetProfile(entity, out var profileId))
        {
            shell.WriteError(Loc.GetString("cmd-ncstory-error-no-character", ("username", args[0])));
            return;
        }

        var done = args.Length switch
        {
            1 => true,
            4 when args[1] == "set" => _stories.TrySetChapter(profileId, args[2], args[3]),
            3 when args[1] == "reset" => _stories.TryResetStory(profileId, args[2]),
            3 when args[1] == "flag" => _stories.TrySetFlag(profileId, args[2], true),
            4 when args[1] == "flag" && args[3] == "off" => _stories.TrySetFlag(profileId, args[2], false),
            _ => (bool?) null,
        };

        if (done == null)
        {
            shell.WriteError(Loc.GetString("cmd-ncstory-error-args"));
            return;
        }

        if (done == false)
            shell.WriteError(Loc.GetString("cmd-ncstory-error-failed"));

        if (_stories.Describe(profileId) is not { } lines)
        {
            shell.WriteError(Loc.GetString("cmd-ncstory-error-not-loaded", ("username", args[0])));
            return;
        }

        foreach (var line in lines)
        {
            shell.WriteLine(line);
        }
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.SessionNames(players: _players),
                Loc.GetString("cmd-ncstory-arg-user")),
            2 => CompletionResult.FromOptions(new[] { "set", "reset", "flag" }),
            3 when args[1] is "set" or "reset" => CompletionResult.FromHintOptions(
                _prototypes.EnumeratePrototypes<NCStorylinePrototype>().Select(story => story.ID),
                Loc.GetString("cmd-ncstory-arg-story")),
            4 when args[1] == "set" && _prototypes.TryIndex<NCStorylinePrototype>(args[2], out var story) =>
                CompletionResult.FromHintOptions(story.Chapters.Select(chapter => chapter.Id),
                    Loc.GetString("cmd-ncstory-arg-chapter")),
            4 when args[1] == "flag" => CompletionResult.FromOptions(new[] { "off" }),
            _ => CompletionResult.Empty,
        };
    }
}
