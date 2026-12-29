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
                while (form.game.Result == null)
                {
                    if (form.failed) throw new Exception(form.hint.Text);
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
                if (form.failed || !triedUndo || form.game.Reason != "bear-off") throw new Exception(form.hint.Text);
                result = 0;
            }
            catch (Exception error) { File.WriteAllText(Path.Combine(folder, "ui-error.txt"), error.ToString()); }
            finally { form.Close(); }
        };
        Application.Run(form);
        return result;
    }
}
