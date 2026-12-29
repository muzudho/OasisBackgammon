namespace OasisBackgammon;

// エンジンを実際に起動し、プレイヤーが最初の合法手を選び続ける。
// テスト用の対局は通常の棋譜フォルダーに混ぜない。
internal sealed partial class MatchForm
{
    internal static int TestUi(string folder)
    {
        using var form = new MatchForm([EngineSpec.Default()]);
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        int result = 1;
        form.Shown += async (_, _) =>
        {
            try
            {
                while (form.busy) await Task.Delay(20);
                bool triedUndo = false;
                bool sawOpponent = false;
                while (form.game.Result == null || form.replay != null)
                {
                    if (form.failed) throw new Exception(form.hint.Text);
                    if (form.replay is { } review)
                    {
                        int count = form.game.History.Count;
                        var start = form.board.State;
                        if (form.shownSteps != 0 || start != review.Start || form.board.Sources.Count != 0)
                            throw new Exception("Opponent preview failed");
                        foreach (var step in review.Steps)
                        {
                            var expected = form.board.State.ApplyStep(step);
                            await form.Commit();
                            if (form.board.LastStep != step || form.board.State.Pips(true) != expected.Pips(true) ||
                                form.board.State.Pips(false) != expected.Pips(false))
                                throw new Exception("Opponent movement failed");
                            if (!sawOpponent)
                            {
                                using var shot = new Bitmap(form.Width, form.Height);
                                form.DrawToBitmap(shot, new Rectangle(Point.Empty, form.Size));
                                shot.Save(Path.Combine(folder, "opponent.png"));
                                form.undo.PerformClick();
                                if (form.board.State != start) throw new Exception("Replay undo failed");
                                await form.Commit();
                                sawOpponent = true;
                            }
                        }
                        await form.Commit();
                        if (form.replay != null || form.game.History.Count != count || form.board.LastStep != null)
                            throw new Exception("Replay changed the record");
                        continue;
                    }
                    var steps = form.moves[0].Steps;
                    if (steps.Length > 0)
                    {
                        form.example.PerformClick();
                        form.example.PerformClick();
                        if (form.board.Selected != steps[0].From) throw new Exception("Example failed");
                        form.Pick(steps[0].From);
                    }
                    foreach (var step in steps)
                    {
                        if (!form.board.Sources.Contains(step.From)) throw new Exception("No origin");
                        form.Pick(step.From);
                        if (!form.board.Targets.Contains(step.To)) throw new Exception("No target");
                        if (!triedUndo)
                        {
                            using var image = new Bitmap(form.Width, form.Height);
                            form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                            image.Save(Path.Combine(folder, "board.png"));
                            form.Pick(step.To);
                            form.undo.PerformClick();
                            if (form.path.Count != 0) throw new Exception("Undo failed");
                            form.Pick(step.From);
                            triedUndo = true;
                        }
                        form.Pick(step.To);
                    }
                    if (!form.confirm.Enabled) throw new Exception("Cannot confirm turn");
                    await form.Commit();
                }
                if (form.failed || !sawOpponent || !triedUndo || form.game.Reason != "bear-off") throw new Exception(form.hint.Text);
                result = 0;
            }
            catch (Exception error) { File.WriteAllText(Path.Combine(folder, "ui-error.txt"), error.ToString()); }
            finally { form.Close(); }
        };
        Application.Run(form);
        return result;
    }
}
