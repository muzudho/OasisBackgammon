using Felt;

namespace OasisBackgammon;

internal sealed partial class MatchForm : Form
{
    private readonly FeltBoard board = new();
    private readonly ComboBox bots = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label turn = new(), hint = new(), blue = new(), amber = new(), last = new();
    private readonly Font diceFont = new("Segoe UI Symbol", 26);
    private readonly FlowLayoutPanel dice = new() { WrapContents = false };
    private readonly Button example = new();
    private readonly Button confirm = new(), undo = new(), restart = new();
    private readonly List<Step> path = [];
    private readonly CancellationTokenSource closing = new();
    private readonly IReadOnlyList<EngineSpec> players;
    private Game game = new();
    private Roll roll;
    private List<Turn> moves = [];
    private EngineClient? bot;
    private DateTimeOffset started;
    private bool busy, failed;
    private readonly Label goal = new();
    // 確定済みの相手の番だけを再生する。巻き戻してもエンジンや棋譜は進めない。
    private sealed record Replay(Position Start, Step[] Steps, string Summary);
    private Replay? replay;
    private int shownSteps;
    private bool preview, paused;
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 40 };
    private readonly Panel track = new() { BackColor = Color.FromArgb(219, 221, 210) };
    private readonly Panel remaining = new() { Dock = DockStyle.Left };
    private long frameStart;
    private int frameLength;
    private int ActiveStep => preview ? shownSteps : shownSteps - 1;

    public MatchForm(IReadOnlyList<EngineSpec> players)
    {
        this.players = players;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Yu Gothic UI", 11);
        Text = "バックギャモン  |  Oasis Backgammon";
        ClientSize = new(1160, 690);
        MinimumSize = new(960, 630);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(249, 246, 237);
        ForeColor = Color.FromArgb(29, 52, 57);

        void Place(Control c, int x, int y, int width, int height, string label = "", int size = 11)
        {
            c.SetBounds(x, y, width, height);
            if (label.Length > 0) c.Text = label;
            if (size != 11) c.Font = new Font(Font.FontFamily, size, FontStyle.Bold);
            if (c is Label l) l.TextAlign = ContentAlignment.MiddleLeft;
            if (c is Button b)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.Cursor = Cursors.Hand;
                b.FlatAppearance.BorderColor = Color.FromArgb(193, 202, 192);
            }
            c.Anchor = x >= 900 ? AnchorStyles.Right | AnchorStyles.Top : AnchorStyles.Left | AnchorStyles.Top;
            Controls.Add(c);
        }

        Place(new Label(), 22, 12, 335, 46, "バックギャモン", 22);
        Place(new Label(), 365, 19, 145, 32, "OASIS   /   FELT", 11);
        Place(amber, 535, 17, 350, 37);
        amber.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        amber.ForeColor = Color.FromArgb(146, 77, 11);
        Place(board, 20, 65, 868, 563);
        board.Anchor |= AnchorStyles.Right | AnchorStyles.Bottom;
        board.Pick += Pick;
        Place(blue, 22, 636, 355, 37);
        blue.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        blue.ForeColor = Color.FromArgb(24, 92, 170);
        Place(last, 380, 636, 510, 37);
        last.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        last.AutoEllipsis = true;

        Place(new Label(), 910, 21, 222, 28, "対局相手（次の対局から）", 10);
        Place(bots, 910, 56, 228, 36);
        foreach (var player in players) bots.Items.Add(player.Name);
        bots.SelectedIndex = 0;
        Place(restart, 910, 99, 228, 42, "新しい対局");
        restart.Click += async (_, _) => await BeginGame();
        Place(turn, 910, 159, 230, 44, "準備中", 17);
        Place(dice, 908, 210, 236, 62);
        Place(hint, 910, 274, 232, 116);
        Place(track, 910, 391, 228, 10);
        track.Controls.Add(remaining);
        track.Visible = false;
        clock.Tick += (_, _) => TickReplay();
        Place(confirm, 910, 412, 228, 48, "手を確定", 12);
        confirm.BackColor = Color.FromArgb(18, 93, 80);
        confirm.ForeColor = Color.White;
        confirm.Click += async (_, _) => await Commit();
        Place(undo, 910, 472, 109, 42, "一つ戻す");
        undo.Click += (_, _) =>
        {
            if (replay != null)
            {
                shownSteps--;
                preview = true;
                paused = true;
                UpdateView();
                return;
            }
            if (board.Selected < 0 && path.Count > 0) path.RemoveAt(path.Count - 1);
            board.Selected = -1;
            UpdateView();
        };
        var help = new Button();
        Place(help, 1029, 472, 109, 42, "遊び方");
        help.Click += (_, _) => WithClockStopped(() => MessageBox.Show(this, Instructions, "はじめてのバックギャモン"));
        Place(example, 910, 526, 228, 40, "動かし方の例を見る");
        example.Click += (_, _) =>
        {
            if (replay != null)
            {
                FinishReplay();
                return;
            }
            var step = NextSteps().First();
            if (board.Selected != step.From) Pick(step.From);
            string from = step.From == 25 ? "バー" : step.From.ToString();
            string to = step.To == 0 ? "上がり" : step.To.ToString();
            hint.Text = $"例　{from} → {to}（出目 {step.Die}）\n移動元を選びました。黄色い印の「{to}」を押してみましょう。";
        };
        Place(goal, 910, 574, 230, 104, "", 10);
        Shown += async (_, _) => await BeginGame();
    }

    private const string Instructions = """
        青があなた、琥珀が相手。先に15枚を盤の外へ出すと勝ちです。
        最初は青と琥珀が１個ずつ振り、大きい方がその２個を使います。
        次の番からは２個ずつ自動で振ります。

        琥珀の番は自動です。色のついたサイコロと同じ色の矢印が移動を示します。
        バーが空になると次へ進みます。「一時停止」や「一つ戻す」で見直せます。
        琥珀は青とは逆に１から24を目指し、19〜24に集めてから上がります。

        ① 緑の輪の駒をクリックし、黄色い移動先をクリックします。
        ② 青は上段の24から左へ進み、13→12で下段に折り返し、
           下段を左から右へ、１番に向かいます。出目ごとに別の駒も動かせます。
        ③ ゾロ目は４回。使える目は全部使い、片方しか使えず選べるなら
           大きい目を使います。動けない番は「パス」を押します。
        ④ 相手１枚に重なると中央のバーに送れます。自分が取られたら
           バーから24〜19へ戻すのが最優先。相手２枚以上の場所は通過のみです。
        ⑤ 全員が１〜６に集まれば、数字ぴったりで右の「上がり」へ。
           奥に駒がなければ大きな出目でも上がれます。

        確定前なら何度でも戻せます。残りの数字は全駒のゴールまでの距離です。
        """;

    private IEnumerable<Turn> Candidates() => moves.Where(m => m.Steps.Take(path.Count).SequenceEqual(path));
    private IEnumerable<Step> NextSteps() => Candidates().Where(m => m.Steps.Length > path.Count)
        .Select(m => m.Steps[path.Count]);

    private void Pick(int at)
    {
        if (replay != null || busy || failed || game.Result != null || !game.Current.First) return;
        if (board.Targets.Contains(at))
        {
            path.Add(NextSteps().First(m => m.From == board.Selected && m.To == at));
            board.Selected = -1;
        }
        else board.Selected = board.Sources.Contains(at) && at != board.Selected ? at : -1;
        UpdateView();
    }

    private void UpdateView()
    {
        var p = replay?.Start ?? game.Current;
        IEnumerable<Step> played = replay == null ? path : replay.Steps.Take(shownSteps);
        var before = p;
        foreach (var step in played)
        {
            before = p;
            p = p.ApplyStep(step);
        }
        board.LastStep = null;
        int home = Enumerable.Range(1, 6).Sum(i => Math.Max(0, p[i]));
        goal.Text = home + p.Off(true) < 15
            ? $"青を右下の１〜６に集めよう\n集まった駒　{home} / 15 枚\n全員揃ったら右へ出します。\n先に15枚出せば勝ち！"
            : $"右の「上がり」へ出そう\n上がった青　{p.Off(true)} / 15 枚\n先に15枚出せば勝ち！";
        board.State = p;
        blue.Text = $"●  あなた    残り {p.Pips(true)} マス   ／   上がり {p.Off(true)} 枚";
        amber.Text = $"●  琥珀    残り {p.Pips(false)} マス   ／   上がり {p.Off(false)} 枚";
        bool active = replay == null && !busy && !failed && game.Result == null && p.First;
        board.Sources = active ? NextSteps().Select(m => m.From).ToHashSet() : [];
        board.Targets = active ? NextSteps().Where(m => m.From == board.Selected).Select(m => m.To).ToHashSet() : [];
        board.Invalidate();
        bool full = active && board.Sources.Count == 0;
        confirm.Text = full && path.Count == 0 ? "パス" : "手を確定";
        confirm.Enabled = full;
        example.Text = "動かし方の例を見る";
        example.Enabled = active && !full;
        undo.Enabled = active && (path.Count > 0 || board.Selected >= 0);
        restart.Enabled = bots.Enabled = !busy;
        turn.ForeColor = blue.ForeColor;
        turn.Text = failed ? "対局を中断" : game.Result switch
        {
            "first-win" => "あなたの勝ち！",
            "second-win" => "琥珀の勝ち",
            "draw" => "引き分け",
            _ => busy ? "対局を準備中…" : "あなたの番"
        };
        clock.Stop();
        track.Visible = replay != null && !failed;
        if (failed) { ShowDice([]); return; }
        if (replay != null)
        {
            ShowOpponent(replay, preview ? p : before);
            ShowDice(played);
            StartFrame();
            return;
        }
        if (game.Result != null)
        {
            hint.Text = "対局終了。棋譜を保存しました。";
            goal.Text = "";
        }
        else if (busy) hint.Text = "フェルトと通信中です。";
        else if (full) hint.Text = path.Count == 0 ? "動かせる駒がありません。パスで相手の番へ。" : "この手でよければ「手を確定」を押してください。";
        else if (board.Selected >= 0)
        {
            var choices = NextSteps().Where(s => s.From == board.Selected).Distinct();
            hint.Text = "黄色い行き先をクリック。\n" + string.Join("\n", choices.Select(s => Describe(p, s)));
        }
        else
        {
            var step = NextSteps().First();
            string guide = p.Bar > 0 ? "中央のバーの青を先に戻します。"
                : step.To == 0 ? "右の「上がり」へ出せます。"
                : "緑の輪の青い駒をクリック。";
            hint.Text = $"{guide}\n例　{Describe(p, step)}\n" +
                (roll.A == roll.B ? "ゾロ目は４回動けます。" : "出目ごとに駒を選べます。");
        }
        ShowDice(played);
    }

    private static string PointName(int point) => point switch
    {
        25 => "バー", 0 => "上がり", _ => point.ToString()
    };

    private static string Describe(Position before, Step step)
    {
        string hit = step.To != 0 && before.Own(step.To) == -1 ? "（取る）" : "";
        return $"{step.Die}の目で {PointName(step.From)} → {PointName(step.To)}{hit}";
    }

    private void ShowOpponent(Replay review, Position before)
    {
        int count = review.Steps.Length;
        turn.Text = count == 0 ? "相手の番" : $"相手の番　{ActiveStep + 1} / {count}";
        turn.ForeColor = amber.ForeColor;
        confirm.Enabled = true;
        confirm.Text = paused ? "再生を続ける" : "一時停止";
        undo.Enabled = shownSteps > 0;
        example.Enabled = true;
        example.Text = game.Result != null ? "結果を見る" : "自分の番へ進む";
        if (count == 0)
        {
            hint.Text = "琥珀は動ける駒がないので、パスしました。";
            return;
        }

        var step = review.Steps[ActiveStep];
        board.LastStep = step;
        bool hit = step.To != 0 && before.Own(step.To) == -1;
        // 琥珀はバーを０、上がりを25として大きい番号へ進む。
        int distance = (step.To == 0 ? 25 : step.To) - (step.From == 25 ? 0 : step.From);
        string note = distance < step.Die ? "余った目は使わず上がり" :
            hit ? "青１枚を中央のバーへ" :
            step.From == 25 ? "中央のバーから復帰" :
            step.To == 0 ? "琥珀が１枚上がり" : "琥珀は番号が増える方へ";
        hint.Text = $"{(preview ? "これから" : "移動後")}　{PointName(step.From)} → {PointName(step.To)}\n" +
            $"出目 {step.Die}　進む距離 {distance} マス\n{note}\n" +
            (paused ? "一時停止中" : preview ? "バーが空になると動きます。" :
            shownSteps < count ? "次の出目へ進みます。" : game.Result == null ? "次はあなたの番です。" : "まもなく結果を表示します。");
    }

    // 遅延したタイマー通知が来ても、１回で複数の移動を飛ばさない。
    private void StartFrame()
    {
        frameLength = preview ? 1800 : 1500;
        remaining.BackColor = board.LastStep == null ? amber.ForeColor : board.MoveColor;
        remaining.Width = track.ClientSize.Width;
        frameStart = Environment.TickCount64;
        if (!paused && !busy && !closing.IsCancellationRequested) clock.Start();
    }

    private void TickReplay()
    {
        if (!clock.Enabled || replay == null) return;
        long left = Math.Max(0, frameLength - (Environment.TickCount64 - frameStart));
        remaining.Width = (int)(track.ClientSize.Width * left / frameLength);
        if (left > 0) return;
        if (preview)
        {
            shownSteps++;
            preview = false;
        }
        else if (shownSteps < replay.Steps.Length) preview = true;
        else
        {
            FinishReplay();
            return;
        }
        UpdateView();
    }

    private void WithClockStopped(Action action)
    {
        bool running = clock.Enabled;
        clock.Stop();
        try { action(); }
        finally
        {
            if (running && !closing.IsCancellationRequested && replay != null) StartFrame();
        }
    }

    private void ShowDice(IEnumerable<Step> played)
    {
        while (dice.Controls.Count > 0) dice.Controls[0].Dispose();
        if (failed || roll.A == 0 || (game.Result != null && replay == null)) return;
        var values = roll.A == roll.B ? new List<int> {roll.A, roll.A, roll.A, roll.A} : [roll.A, roll.B];
        // 振った順と使う順は異なる。ゾロ目のときも１回分ずつ照合する。
        var used = played.Select(s => s.Die).ToList();
        int shown = 0;
        foreach (int value in values)
        {
            bool spent = used.Remove(value);
            bool current = board.LastStep?.Die == value && (roll.A != roll.B || shown == ActiveStep);
            shown++;
            if (replay == null && spent) continue;
            var face = new Label { Text = char.ConvertFromUtf32(0x267F + value),
                BackColor = current ? board.MoveColor : spent ? Color.Gainsboro : Color.White,
                ForeColor = spent && !current ? Color.DimGray : Color.Black,
                Font = diceFont, TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(49 * DeviceDpi / 96, 49 * DeviceDpi / 96), Margin = new Padding(3 * DeviceDpi / 96), AccessibleName = $"出目 {value}" };
            dice.Controls.Add(face);
        }
    }

    private async Task BeginGame()
    {
        if (busy) return;
        if (!failed && (game.History.Count > 0 || path.Count > 0) && game.Result == null)
        {
            bool restartGame = false;
            WithClockStopped(() => restartGame = MessageBox.Show(this, "今の対局を中断しますか？", Text,
                MessageBoxButtons.YesNo) == DialogResult.Yes);
            if (!restartGame) return;
        }
        await Run(async () =>
        {
            replay = null;
            await Release();
            failed = false;
            started = DateTimeOffset.UtcNow;
            roll = Roll.Throw(Random.Shared, true);
            game = new Game(roll.A > roll.B);
            path.Clear();
            moves.Clear();
            board.Selected = -1;
            last.Text = $"最初の出目　青 {roll.A} ・ 琥珀 {roll.B}　青からスタート";
            bot = await EngineClient.Start(players[bots.SelectedIndex], closing.Token);
            if (!game.Current.First) await bot.Command("clear_board second", closing.Token);
            await Respond();
        });
    }

    private async Task Respond()
    {
        if (game.Result == null && !game.Current.First)
        {
            string move = await bot!.Command($"genmove second {roll}", closing.Token);
            var start = game.Current;
            var steps = start.Turns(roll).First(t => t.ToString() == move).Steps;
            game.Play(roll, move);
            string route = steps.Length == 0 ? "パス" :
                string.Join("  ", steps.Select(s => $"{PointName(s.From)}→{PointName(s.To)}"));
            string summary = $"相手の手　{roll.A}・{roll.B}　{route}";
            replay = new Replay(start, steps, summary);
            shownSteps = 0;
            preview = steps.Length > 0;
            paused = false;
            last.Text = game.History.Count == 1 ? $"初投　青 {roll.A} ・ 琥珀 {roll.B}　相手が先手です" : $"相手の出目　{roll.A}・{roll.B}";
        }
        if (game.Result != null)
        {
            var human = new Participant("あなた", "human", null, null, new Dictionary<string,string>());
            Match.Save(Path.Combine(Program.RecordRoot, Guid.NewGuid().ToString("N")), started, human, bot!.Participant, game);
            await Release();
            return;
        }
        if (replay == null) moves = game.Current.Turns(roll);
    }

    private void FinishReplay()
    {
        last.Text = replay!.Summary;
        replay = null;
        if (game.Result == null)
        {
            roll = Roll.Throw(Random.Shared, false);
            moves = game.Current.Turns(roll);
        }
        UpdateView();
    }

    private async Task Commit()
    {
        if (!confirm.Enabled) return;
        if (replay != null)
        {
            paused = !paused;
            UpdateView();
            return;
        }
        if (bot == null) return;
        await Run(async () =>
        {
            var move = Candidates().First().ToString();
            game.Play(roll, move);
            path.Clear();
            board.Selected = -1;
            await bot.Command($"play first {roll} {move}", closing.Token);
            if (game.Result == null) roll = Roll.Throw(Random.Shared, false);
            await Respond();
        });
    }

    private async Task Run(Func<Task> action)
    {
        busy = true;
        UpdateView();
        try { await action(); }
        catch (Exception error)
        {
            failed = true;
            if (!closing.IsCancellationRequested) hint.Text = error.Message;
        }
        finally
        {
            busy = false;
            if (!IsDisposed) UpdateView();
        }
    }

    private async Task Release()
    {
        var client = bot;
        bot = null;
        if (client != null) await client.DisposeAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!closing.IsCancellationRequested)
        {
            e.Cancel = true;
            clock.Stop();
            closing.Cancel();
            Enabled = false;
            _ = CloseAfterEngine();
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        clock.Dispose();
        diceFont.Dispose();
        closing.Dispose();
        base.OnFormClosed(e);
    }

    private async Task CloseAfterEngine()
    {
        await Task.Yield();
        while (busy) await Task.Delay(20);
        try { await Release(); }
        finally { Close(); }
    }
}
