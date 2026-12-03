// SPDX-License-Identifier: PolyForm-Noncommercial-1.0.0

using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._NC.Persistence;

/// <summary>
/// Wipes the persistent store: <c>ncwipe map|players|all confirm</c>, <c>ncwipe cancel</c> to drop a wipe waiting for
/// the round end, <c>ncwipe</c> alone to see what is waiting and whether persistence is on.
/// </summary>
[AdminCommand(AdminFlags.Host)]
public sealed partial class NCWipeCommand : LocalizedEntityCommands
{
    private const string Confirm = "confirm";

    [Dependency] private NCPersistenceWipeSystem _wipe = default!;
    [Dependency] private NCPersistenceModeSystem _mode = default!;

    public override string Command => "ncwipe";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length == 0)
        {
            shell.WriteLine(Loc.GetString(_mode.Enabled ? "cmd-ncwipe-status-on" : "cmd-ncwipe-status-off"));
            shell.WriteLine(Loc.GetString("cmd-ncwipe-status-pending", ("scope", ScopeName(_wipe.Pending))));
            return;
        }

        if (args[0] == "cancel")
        {
            _wipe.Cancel();
            shell.WriteLine(Loc.GetString("cmd-ncwipe-cancelled"));
            return;
        }

        NCPersistenceWipeScope? parsed = args[0] switch
        {
            "map" => NCPersistenceWipeScope.Map,
            "players" => NCPersistenceWipeScope.Players,
            "all" => NCPersistenceWipeScope.All,
            _ => null,
        };

        if (parsed is not { } scope || args.Length > 2)
        {
            shell.WriteError(Loc.GetString("cmd-ncwipe-error-args"));
            return;
        }

        if (args.Length < 2 || args[1] != Confirm)
        {
            shell.WriteLine(Loc.GetString($"cmd-ncwipe-warning-{args[0]}"));
            shell.WriteLine(Loc.GetString("cmd-ncwipe-warning-confirm", ("scope", args[0])));
            return;
        }

        shell.WriteLine(Loc.GetString(_wipe.Wipe(scope) ? "cmd-ncwipe-done" : "cmd-ncwipe-scheduled",
            ("scope", ScopeName(scope))));
    }

    private string ScopeName(NCPersistenceWipeScope scope)
    {
        return Loc.GetString(scope switch
        {
            NCPersistenceWipeScope.Map => "cmd-ncwipe-scope-map",
            NCPersistenceWipeScope.Players => "cmd-ncwipe-scope-players",
            NCPersistenceWipeScope.All => "cmd-ncwipe-scope-all",
            _ => "cmd-ncwipe-scope-none",
        });
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(["map", "players", "all", "cancel"],
                Loc.GetString("cmd-ncwipe-hint-scope")),
            2 when args[0] is "map" or "players" or "all" => CompletionResult.FromHintOptions([Confirm],
                Loc.GetString("cmd-ncwipe-hint-confirm")),
            _ => CompletionResult.Empty,
        };
    }
}
