using GameOasis.Shared.LocalApplications;
using OasisBackgammon;

internal static class Program
{
    private static string? testRecords;
    internal static string RecordRoot => testRecords ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OasisBackgammon", "LocalMatch", "Records");
    internal static string LobbyRoot => Environment.GetEnvironmentVariable("GAMEOASIS_DATA_DIRECTORY") is { Length: > 0 } root
        ? Path.GetFullPath(root) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KifuwarabeGo2026");

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is [EngineProtocolServiceRequest.Command, var protocolRequest])
                return LocalApplicationEngineProtocolService.RunAsync(protocolRequest, EngineClient.Protocol, EngineClient.Check).GetAwaiter().GetResult();
            if (args is [LeagueGameRequest.Command, var leagueRequest])
                return LocalLeague.RunMatch(leagueRequest, Match.Play).GetAwaiter().GetResult();
            if (args is ["--register-package"])
            {
                Registration.RegisterPackage(CancellationToken.None).GetAwaiter().GetResult();
                ReportFolders();
                return 0;
            }
            if (args is ["--register-with-game-oasis"])
            {
                new LocalApplicationCatalog(Path.Combine(LobbyRoot, "local-applications.local.json")).Register(Path.Combine(AppContext.BaseDirectory, "local-app.json"));
                ReportFolders();
                return 0;
            }
            if (args is ["--report-record-folders"])
            {
                ReportFolders();
                return 0;
            }
            if (args is ["--test-ui", var folder])
            {
                ApplicationConfiguration.Initialize();
                testRecords = Path.Combine(Path.GetFullPath(folder), "ui-game");
                Directory.CreateDirectory(testRecords);
                return MatchForm.TestUi(Path.GetFullPath(folder));
            }
            var players = new List<EngineSpec>();
            if (args is ["--game-oasis-launch", var request])
            {
                var launch = LocalApplicationRequest.Read(request);
                foreach (var entry in launch.Entries)
                {
                    var engine = launch.Engines.FirstOrDefault(x => x.Id == entry.EngineId && x.ConfirmedProtocols.Contains(EngineClient.Protocol));
                    if (engine != null)
                        players.Add(new(entry.Name, engine.Executable, engine.Arguments, engine.WorkingDirectory, entry.Options, entry.Id));
                }
            }
            else if (args is ["--engine", var path]) players.Add(new("Felt", Path.GetFullPath(path)));
            else if (args.Length != 0) throw new ArgumentException("未知の起動引数");
            if (players.Count == 0)
            {
                var felt = EngineSpec.Default();
                players.Add(felt with { Name = "フェルト 入門", EntryId = "felt-random",
                    Options = new Dictionary<string, string> { ["RandomOnly"] = "true" } });
                players.Add(felt with { Name = "フェルト 標準", EntryId = "felt-baseline" });
            }
            ReportFolders();
            ApplicationConfiguration.Initialize();
            players.Sort((a, b) => IsBeginner(b).CompareTo(IsBeginner(a)));
            Application.Run(new MatchForm(players));
            return 0;
        }
        catch (Exception error)
        {
            if (args.Length == 0 || args[0] == "--game-oasis-launch") MessageBox.Show(error.Message, "バックギャモン");
            else Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static bool IsBeginner(EngineSpec spec) =>
        spec.Options?.TryGetValue("RandomOnly", out var value) == true && bool.TryParse(value, out bool random) && random;

    private static void ReportFolders()
    {
        var path = Path.Combine(LobbyRoot, "reports", "oasisbackgammon-local", "record-folders.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        LocalLeague.Write(path, new { schemaVersion = 1, folders = new[] { new { id = "default", label = "ローカル対局", directory = RecordRoot } } });
    }
}
