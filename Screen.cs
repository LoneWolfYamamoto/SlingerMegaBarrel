// Screen.cs - Slinger Mega Barrel Bomb: the settings screen, drawn inside a menu mod or the loader's menu (the render thread).
using System;
using System.Runtime.CompilerServices;
using ImGuiNET;
using Ui = EmbeddedModMenu.Ui;

namespace SlingerMegaBarrel
{
    public partial class Plugin
    {
        private static readonly Config Defaults = new();

        private string T(string en, string ja) => _config.Japanese ? ja : en;

        public void OnImGuiRender()
        {
            var c = _config;
            if (c == null || _unloading) return;
            try { DrawSettings(c); }
            catch (Exception e) { Error("the settings screen", e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DrawSettings(Config c)
        {
            ImGui.PushID("SlingerMegaBarrel");
            try { DrawRows(c); }
            finally { ImGui.PopID(); }
        }

        // no Begin, Push or table calls in here, so nothing is left open when a line throws
        private void DrawRows(Config c)
        {
            bool ja = c.Japanese;
            if (!Ui.InMenu)
            {
                bool on = c.Enabled;
                if (Ui.Check("enabled", Ui.Enabled(ja), ref on)) c.Enabled = on;
            }
            Ui.Note(StateText(c));
            string warn = WarnText(c);
            if (warn != null) Ui.Warn(warn);
            if (_saveBroken) Ui.Warn(T("The settings file could not be read, so changes are lost when you close the game.",
                                       "設定ファイルが読めなかったので、変えた所はゲームを閉じるまでです。"));
            ImGui.Spacing();

            bool loaded = _loadedNow;
            if (Ui.Check("loaded", T("Barrel loaded", "タル爆弾を装填"), ref loaded,
                         T("While loaded, each aimed slinger shot carries a Mega Barrel Bomb. Each shot also uses one slinger ammo. The Sword & Shield's aimed slinger bursts become normal shots meanwhile. It is unloaded when you go back to town.",
                           "装填している間は、狙って撃つスリンガーの弾が、大タル爆弾G になります。1 発ごとに、スリンガーの弾も 1 つ使います。片手剣で狙って撃つ強化撃ちは、その間、普通の弾になります。拠点に戻ると外れます。"),
                         _ready && c.Enabled && (_hereNow || loaded))) _loadAsked = loaded ? 1 : -1;
            DrawKey(c);

            ImGui.Spacing();
            ImGui.TextUnformatted(T("Each shot uses", "1 発ごとに使う物"));
            if (Ui.Pick("cost0", T("One from the pouch", "ポーチの 1 個"), c.Cost == 0)) c.Cost = 0;
            if (Ui.Pick("cost1", T("Pouch, then item box", "ポーチ、なければボックス"), c.Cost == 1,
                        T("When the pouch has none left, one is taken from your item box, also in a quest.", "ポーチになくなると、クエスト中でも、アイテムボックスから 1 個使います。"))) c.Cost = 1;
            if (Ui.Pick("cost2", T("Nothing", "何も使わない"), c.Cost == 2)) c.Cost = 2;

            ImGui.Spacing();
            float v = Config.Distance(c.MinDistance);
            string normal = T($"{Defaults.MinDistance:0} m", $"{Defaults.MinDistance:0} m");
            if (Ui.Slider("nearest", T("Shortest distance", "一番近い距離"), ref v, Config.NearestLimit, Config.FarthestLimit, "%.1f m", Ui.Default(ja, normal),
                          T("A shot that would blow up nearer to you than this stays a normal shot. The blast hurts you within about 4.5 m. " +
                            "Above 7 m, a barrel may show for a moment before such a shot ends.",
                            "爆発がこれより近くになる弾は、普通の弾のままです。爆発は、4.5 m くらいまで自分にも当たります。" +
                            "7 m より長くすると、そういう弾でも、タル爆弾が一瞬見えることがあります。")))
                c.MinDistance = Config.Distance(MathF.Round(v * 2f) / 2f);
            bool text = c.ShowText;
            if (Ui.Check("text", T("Text on the screen", "画面に文字を出す"), ref text,
                         T("Shows the loaded bomb while you aim, and short messages.", "狙っている間、装填した爆弾と残りの数を出します。短い知らせも出ます。"))) c.ShowText = text;

            ImGui.Spacing();
            if (Ui.Fold("advanced", Ui.Advanced(ja)))
            {
                bool log = c.WriteLog;
                if (Ui.Check("log", Ui.LogLabel(ja), ref log, Ui.LogHelp(ja))) c.WriteLog = log;
            }
            if (Ui.Reset(ja)) c.Reset();
        }

        private void DrawKey(Config c)
        {
            float font = ImGui.GetFontSize();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(T("Key", "キー"));
            Ui.Help(T("Loads and unloads the barrel.", "装填する・外すを切り替えます。"));
            ImGui.SameLine();
            ImGui.SetNextItemWidth(font * 9f);
            string none = T("no key", "なし"), now = string.IsNullOrWhiteSpace(c.Key) ? none : c.Key;
            if (!ImGui.BeginCombo("###key", now)) return;
            try
            {
                if (ImGui.Selectable(none + "###nokey", now == none)) c.Key = "";
                foreach (var k in LoadKey.Offered)
                    if (ImGui.Selectable(k, string.Equals(k, c.Key, StringComparison.OrdinalIgnoreCase))) c.Key = k;
            }
            finally { ImGui.EndCombo(); }
        }

        // the first line: what the mod does right now
        private string StateText(Config c)
        {
            if (!_ready) return T("Stopped, nothing is changed. SharpPluginLoader's log says why.", "止まっていて、何も変えていません。わけは SharpPluginLoader の記録に出ています。");
            if (!c.Enabled) return T("Off. The slinger is as in the game.", "切ってあります。スリンガーはゲームのままです。");
            if (_stoppedNow) return T("Something was not as expected, so there are no more barrels until the next quest.", "思ったとおりに動かなかったので、次のクエストまで止まっています。");
            if (!_hereNow) return T("Works in quests, expeditions, the Guiding Lands and the training area.", "クエスト、探索、導きの地、トレーニングエリアで使えます。");
            if (!_loadedNow)
                return string.IsNullOrWhiteSpace(c.Key) || _key.Unknown ? T("Not loaded. Tick the box below.", "まだ装填していません。下の欄で装填できます。")
                                                                       : T($"Not loaded. Press {c.Key} to load.", $"まだ装填していません。{c.Key} を押すと装填します。");
            if (_noAmmoNow) return T("Loaded, but the slinger is empty. Pick up slinger ammo first.", "装填しましたが、スリンガーの弾がありません。先に弾を拾ってください。");
            int bombs = _bombsNow;
            return bombs == Launcher.Endless || bombs < 0 ? T("Loaded. Aim and shoot.", "装填しました。狙って撃ってください。")
                                                         : T($"Loaded: {bombs} left. Aim and shoot.", $"装填しました。残り {bombs} 個です。狙って撃ってください。");
        }

        private string WarnText(Config c)
        {
            if (!_ready) return null;
            if (_key.Unknown) return T($"\"{c.Key}\" is not a key name.", $"「{c.Key}」というキーはありません。");
            if (_payProblem) return T("Bombs cannot be taken from the pouch with this game version. Only shots that use nothing work.", "ポーチから爆弾を使えないので、いまは「何も使わない」だけが働きます。");
            if (c.Cost == 1 && Game.WhyNoBox != null) return T("The item box cannot be used. Bombs come from the pouch only.", "ボックスからは使えません。ポーチの爆弾だけを使います。");
            if (_loadedNow && _bombsNow == -1) return T("The pouch cannot be read right now.", "いまはポーチが読めません。");
            return null;
        }
    }
}
