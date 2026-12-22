using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// The run's menu screens in the brand's look (phase 8a; brand menus/): the title with the opening theme, the pause on the Ink
/// page with the bagua, "Choose one." with its confirm step for scrolls and rewards, "Choose a button.", the chamber card before
/// a fight, and the verdict at the end. English only (game/text/strings.csv). The practice arena keeps its developer menu (Q25).
/// <para>
/// Buttons on these screens: ✕ (K, Space) or Enter chooses, ○ (L) or Esc goes back where there is a back; any other button
/// chooses too, as before. On "Choose a button." every button is the button it puts the technique on.
/// </para>
/// </summary>
public partial class Arena
{
    private MenuPage _page = null!;
    /// <summary>The playtest text's layer (the event line, the help), hidden behind the title.</summary>
    private Control _playtest = null!;

    /// <summary>The title is up (at launch, and after a run ends or is given up).</summary>
    private bool _onTitle = true;
    private int _titleRow;
    /// <summary>The confirm step is up (a scroll, a reward, abandoning the run); Back is focused instead of Confirm.</summary>
    private bool _asking, _askBack;
    private int _pauseRow;
    /// <summary>Browsing your buttons in the pause (Techniques): the focused one, or -1.</summary>
    private int _listRow = -1;
    /// <summary>The title has been left once on this machine (the first launch's line about flashing then goes: Q37).</summary>
    private bool _titleSeen;

    private const string TitleSeenKey = "title_seen";

    private bool TitleUp => _runMode && _onTitle;

    private const int TitleNewRun = 0, TitleQuit = 1;
    private const int PauseResume = 0, PauseTechniques = 1, PauseFlashing = 2, PauseAbandon = 3, PauseRows = 4;

    private void BuildMenuPage(CanvasLayer layer, Control playtest)
    {
        _playtest = playtest;
        _page = new MenuPage { Name = "Menus" };
        layer.AddChild(_page);
        _titleSeen = LoadFlag(TitleSeenKey);
    }

    // ------------------------------------------------------------------ input

    private static bool IsBack(InputEvent e, Command command, Slot? slot) =>
        slot == Slot.Circle || (command == Command.Menu && e is not InputEventJoypadButton);

    private static bool IsChoose(InputEvent e, Command command, Slot? slot) =>
        (slot != null && slot != Slot.Circle) || command == Command.Restart || (command == Command.Menu && e is InputEventJoypadButton);

    /// <summary>The title: ↑/↓ and choose. True: used.</summary>
    private bool TitleInput(InputEvent e, Command command, Slot? slot)
    {
        if (command == Command.MenuUp || command == Command.MenuDown) _titleRow = 1 - _titleRow;
        else if (IsChoose(e, command, slot) || slot == Slot.Circle)
        {
            if (_titleRow == TitleQuit)
            {
                GetTree().Quit();
                return true;
            }
            LeaveTitle();
        }
        RefreshMenu();
        return true;
    }

    /// <summary>New Run: the title goes, the run's first screen comes, the music turns to the fights'.</summary>
    private void LeaveTitle()
    {
        _onTitle = false;
        _runRow = 0;
        _asking = false;
        _runNote = "";
        if (!_titleSeen)
        {
            _titleSeen = true;
            SaveFlag(TitleSeenKey, true);
        }
        PickMusic();
    }

    /// <summary>Back to the title (a run given up, or over): a new run waits, the opening theme plays.</summary>
    private void GoToTitle()
    {
        _menuOpen = false;
        _asking = false;
        _listRow = -1;
        _runFighting = false;
        if (_run.Phase != RunPhase.ChooseStarter || _run.Chamber != 0) _run.Restart();
        _runRow = 0;
        _runNote = "";
        _onTitle = true;
        _titleRow = TitleNewRun;
        NewDuel();
        RefreshDoors();
        PickMusic();
    }

    private void OpenPause()
    {
        _menuOpen = true;
        _pending = 0;
        _pauseRow = PauseResume;
        _listRow = -1;
        _asking = false;
    }

    /// <summary>The run's pause: the rows, browsing your buttons, abandoning with a confirm step.</summary>
    private bool PauseInput(InputEvent e, Command command, Slot? slot)
    {
        bool back = IsBack(e, command, slot) || command == Command.Menu, choose = IsChoose(e, command, slot) && command != Command.Menu;
        if (_asking)
        {
            if (command == Command.MenuLeft || command == Command.MenuRight) _askBack = !_askBack;
            else if (back) _asking = false;
            else if (choose)
            {
                if (_askBack) _asking = false;
                else
                {
                    GoToTitle();
                    return true;
                }
            }
        }
        else if (_listRow >= 0)
        {
            int n = Slots.All.Length;
            if (command == Command.MenuUp) _listRow = (_listRow + n - 1) % n;
            else if (command == Command.MenuDown) _listRow = (_listRow + 1) % n;
            else if (back) _listRow = -1;
        }
        else if (command == Command.MenuUp) _pauseRow = (_pauseRow + PauseRows - 1) % PauseRows;
        else if (command == Command.MenuDown) _pauseRow = (_pauseRow + 1) % PauseRows;
        else if (back) _menuOpen = false;
        else if (choose)
        {
            switch (_pauseRow)
            {
                case PauseResume: _menuOpen = false; break;
                case PauseTechniques: _listRow = 0; break;
                case PauseFlashing: ToggleReduceFlashing(); break;
                case PauseAbandon: _asking = true; _askBack = false; break;
            }
        }
        RefreshMenu();
        return true;
    }

    /// <summary>A run screen (not the title, not the pause): rows, the confirm step, a button, or a press to go on.</summary>
    private bool ScreenInput(InputEvent e, Command command, Slot? slot)
    {
        bool choose = IsChoose(e, command, slot);
        switch (_run.Phase)
        {
            case RunPhase.PlaceMove:
                if (slot != null || command == Command.Restart) Confirm(slot);
                break;
            case RunPhase.ChooseStarter:
            case RunPhase.Reward:
                if (_asking)
                {
                    if (command == Command.MenuLeft || command == Command.MenuRight) _askBack = !_askBack;
                    else if (IsBack(e, command, slot)) _asking = false;
                    else if (choose)
                    {
                        _asking = false;
                        if (!_askBack) Confirm(slot);
                    }
                    break;
                }
                int rows = RunRows();
                if (command == Command.MenuUp && rows > 0) _runRow = (_runRow + rows - 1) % rows;
                else if (command == Command.MenuDown && rows > 0) _runRow = (_runRow + 1) % rows;
                else if (choose && rows > 0)
                {
                    _asking = true;
                    _askBack = false;
                }
                break;
            case RunPhase.Victory:
            case RunPhase.Defeat:
                if (choose || slot != null) GoToTitle();
                break;
            default:
                if (choose || slot != null) Confirm(slot);
                break;
        }
        RefreshMenu();
        return true;
    }

    // ------------------------------------------------------------------ the views

    /// <summary>Draws the run's menu page for what is up now (or hides it).</summary>
    private void ShowRunPage()
    {
        _page.Show(RunView());
        _playtest.Visible = !TitleUp;
    }

    private MenuView RunView()
    {
        var v = new MenuView { Glyphs = ShotGlyphs ?? _glyphs };
        if (!_runMode) return v;
        if (TitleUp) TitleView(v);
        else if (_menuOpen && (_runFighting || RunRoaming)) PauseView(v);
        else if (RunScreenUp)
        {
            switch (_run.Phase)
            {
                case RunPhase.ChooseStarter: StarterView(v); break;
                case RunPhase.PlaceMove: PlaceView(v); break;
                case RunPhase.Fight: CardView(v); break;
                case RunPhase.Reward: RewardView(v); break;
                case RunPhase.Victory:
                case RunPhase.Defeat: VerdictView(v); break;
            }
        }
        return v;
    }

    private static MenuPrompt Choose(string word) => new(Slot.Cross, "Enter", Words.Of(word));
    private static MenuPrompt Back(string word) => new(Slot.Circle, "Esc", Words.Of(word));

    private void TitleView(MenuView v)
    {
        v.Screen = MenuScreen.Title;
        v.Page = Brand.Theme.Ink;
        v.Rows.Add(new MenuRow { Text = Words.Of("word.new_run") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.quit") });
        v.Focus = _titleRow;
        if (!_titleSeen) v.Line = Words.Of("word.first_launch");
        v.Prompts.Add(Choose("word.select"));
    }

    private string ChamberOf(int chamber) => string.Format(Words.Of("word.chamber_of", "Chamber {0} of {1}"), chamber, _run.Sheet.Fights);

    private void PauseView(MenuView v)
    {
        v.Screen = MenuScreen.Pause;
        v.Page = Brand.Theme.Ink;
        v.Title = Words.Of("word.paused");
        v.Kicker = ChamberOf(_runFighting && _run.Enemy != null ? _run.Enemy.Number : _run.Chamber);
        v.Rows.Add(new MenuRow { Text = Words.Of("word.resume") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.techniques") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.reduce_flashing"), Right = Words.Of(ReduceFlashing ? "word.on" : "word.off") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.abandon_run") });
        v.Focus = _pauseRow;
        v.ListFocus = _listRow;
        FillPlaces(v);
        var you = _run.Player;
        var browsing = _listRow >= 0 ? you[Slots.All[_listRow]] : null;
        if (browsing != null)
        {
            v.NotesHeading = $"{Words.Move(browsing)} · {Words.Category(browsing.Category)}";
            var picks = you.PicksOf(browsing);
            if (picks.Count == 0) v.Notes.Add(Words.Of("word.no_levels", "No levels taken."));
            foreach (var p in picks) v.Notes.Add($"Lv{p.Level} {p.Option}: {Words.English(p.Text)}");
        }
        else if (_listRow < 0)
        {
            v.NotesHeading = Words.Of("word.you", "You");
            v.Notes.Add($"HP {_run.Hp} / {_run.MaxHp}   ·   {Words.Of("word.stamina", "Stamina")} {_run.MaxStamina}   ·   Qi {QiText.OutOf(_run.Qi, _run.MaxQi)}");
            if (you.Knacks.Count > 0)
                v.Notes.Add($"{Words.Of("word.knacks", "Knacks")}: {string.Join(", ", you.Knacks.Select(Words.Knack))}");
        }
        if (_asking)
        {
            v.Ask = Words.Of("word.abandon_this");
            v.AskLine = Words.Of("word.abandon_line", "The run ends here.");
            v.AskBack = _askBack;
        }
        v.Prompts.Add(Back("word.resume"));
        v.Prompts.Add(Choose("word.select"));
    }

    /// <summary>Your eight buttons on the bagua (and the pause's list): each technique's seal, name and level.</summary>
    private void FillPlaces(MenuView v)
    {
        var you = _run.Player;
        foreach (var place in v.Places)
        {
            var t = you[place.Slot];
            place.Empty = t == null;
            if (t == null) continue;
            place.Mark = Words.Seal(t.Category);
            place.Name = Words.Move(t);
            place.Level = you.LevelOf(t);
        }
    }

    private void StarterView(MenuView v)
    {
        v.Screen = MenuScreen.Choose;
        v.Kicker = Words.Of("word.first_technique", "First technique");
        v.Title = Words.Of("word.choose_one");
        foreach (var t in _run.Starters)
            v.Rows.Add(new MenuRow { Text = Words.Move(t), Sub = Words.CategoryDoes(t.Category), Icon = RowIcon.Seal, Mark = Words.Seal(t.Category) });
        v.Focus = _runRow;
        var picked = _run.Starters[Mathf.Clamp(_runRow, 0, _run.Starters.Count - 1)];
        v.Detail = TechniqueDetail(picked);
        Ask(v);
        v.Prompts.Add(Choose("word.choose"));
    }

    private static MenuDetail TechniqueDetail(Technique t) => new()
    {
        Kicker = Words.Category(t.Category), Title = Words.Move(t), Seal = Words.Seal(t.Category),
        Body = Words.CategoryDoes(t.Category),
    };

    /// <summary>The confirm step over the focused row (menus/08).</summary>
    private void Ask(MenuView v)
    {
        if (!_asking || v.Focus < 0 || v.Focus >= v.Rows.Count) return;
        var row = v.Rows[v.Focus];
        v.Ask = Words.Of("word.take_this");
        v.AskLine = row.Right.Length > 0 ? $"{row.Text} {row.Right}" : row.Text;
        v.AskBack = _askBack;
    }

    private void PlaceView(MenuView v)
    {
        v.Screen = MenuScreen.Place;
        var t = _run.Pending!;
        v.Kicker = Words.Of("word.new_technique", "New technique");
        v.NewMark = Words.Seal(t.Category);
        v.NewName = Words.Move(t);
        v.Title = Words.Of("word.choose_button");
        v.Line = _runNote;
        FillPlaces(v);
    }

    private void CardView(MenuView v)
    {
        v.Screen = MenuScreen.Card;
        var e = _run.Enemy!;
        v.Chamber = e.Number;
        string tag = e.IsBoss ? Words.Of("word.boss", "Boss") : e.IsMiniboss ? Words.Of("word.mini_boss", "Mini boss")
            : e.Tier == EnemyTier.Rare ? Words.Of("word.stronger", "A stronger opponent") : "";
        v.Kicker = $"{ChamberOf(e.Number)} · {Words.Door(_run.Door!.Kind)}";
        string rank = RankOf(RunBrainStyle.Id);
        v.Title = rank.Length > 0 ? rank : RunBrainStyle.Name;
        v.Rank = tag;
        var moves = Slots.All.Where(s => e.Loadout[s] != null).Select(s => Words.Move(e.Loadout[s]!)).ToList();
        if (moves.Count > 0) v.CardLines.Add(string.Format(Words.Of("word.knows", "It knows {0}."), AndList(moves)));
        v.CardLines.Add(DoorGives(_run.Door!));
        v.Prompts.Add(Choose("word.fight"));
    }

    /// <summary>"a", "a and b", "a, b and c".</summary>
    private static string AndList(IReadOnlyList<string> items) =>
        items.Count <= 1 ? string.Join("", items) : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];

    /// <summary>What winning behind a door gives, in the game's voice (English only).</summary>
    private string DoorGives(Door d)
    {
        string Cat(Category c) => Words.Category(c);
        return d.Kind switch
        {
            DoorKind.LearnMove => $"Win: learn {Words.Move(d.Move!)}.",
            DoorKind.Medicine => _run.QiRoom > 0 ? "Win: more max HP, stamina or Qi, and a full heal." : "Win: more max HP or stamina, and a full heal.",
            DoorKind.Strength => $"Win: an {Cat(Category.Waigong)} or {Cat(Category.Neigong)} technique levels up.",
            DoorKind.Skill => $"Win: a {Cat(Category.Dianxue)} or {Cat(Category.Qinna)} technique levels up.",
            DoorKind.Mental => $"Win: a {Cat(Category.Qinggong)} or {Cat(Category.Fangshen)} technique levels up.",
            DoorKind.Spirit => $"Win: a {Cat(Category.Lianqi)} technique levels up.",
            DoorKind.Trial => $"Win: learn one of {_run.Sheet.TrialChoices} new techniques.",
            DoorKind.Awakening => $"Win: one of {_run.Sheet.AwakeningChoices} knacks, for the rest of the run.",
            DoorKind.SecretScroll => "Win: a new technique, or a level for one you choose.",
            DoorKind.Elixirs => _run.QiRoom > 0 ? "Win: two of max HP, stamina and Qi, and a full heal." : "Win: more max HP and stamina, and a full heal.",
            _ => "The last fight.",
        };
    }

    private void RewardView(MenuView v)
    {
        v.Screen = MenuScreen.Choose;
        v.Kicker = Words.Door(_run.Door!.Kind);
        v.Title = Words.Of("word.choose_one");
        if (_run.Offers.Count > 0 && _run.Offers[0].Kind == OfferKind.Upgrade)
            v.Line = Words.Of("word.a_or_b", "Take A or B. The other is gone for this run.");
        var details = new List<MenuDetail>();
        foreach (var o in _run.Offers)
        {
            var (row, detail) = OfferRow(o);
            v.Rows.Add(row);
            details.Add(detail);
        }
        v.Focus = _runRow;
        if (_runRow >= 0 && _runRow < details.Count) v.Detail = details[_runRow];
        Ask(v);
        v.Prompts.Add(Choose("word.choose"));
    }

    /// <summary>A reward as a row and the plate beside it (menus/07).</summary>
    private (MenuRow row, MenuDetail detail) OfferRow(Offer o)
    {
        switch (o.Kind)
        {
            case OfferKind.Stats:
            {
                // One gauge per offer (Medicine); the Elixirs' offers raise two: the row names both, the plate draws the first.
                var parts = new List<(RowIcon icon, string name, int now, int after, string shown)>();
                if (o.Hp > 0) parts.Add((RowIcon.HpStroke, Words.Of("word.max_hp", "Max HP"), _run.MaxHp, _run.MaxHp + o.Hp, $"{_run.MaxHp} → {_run.MaxHp + o.Hp}"));
                if (o.Stamina > 0) parts.Add((RowIcon.StaminaStroke, Words.Of("word.max_stamina", "Max Stamina"), _run.MaxStamina, _run.MaxStamina + o.Stamina, $"{_run.MaxStamina} → {_run.MaxStamina + o.Stamina}"));
                if (o.Qi > 0) parts.Add((RowIcon.QiBead, Words.Of("word.max_qi", "Max Qi"), _run.MaxQi, _run.MaxQi + o.Qi, $"{QiIcons.Format(_run.MaxQi)} → {QiIcons.Format(_run.MaxQi + o.Qi)}"));
                if (parts.Count == 0) return (new MenuRow { Text = o.Kind.ToString() }, new MenuDetail());
                var first = parts[0];
                var row = new MenuRow { Icon = first.icon, Text = string.Join(" and ", parts.Select(p => p.name)), Right = string.Join("  ", parts.Select(p => p.shown)) };
                var detail = new MenuDetail { Title = row.Text, Gauge = first.icon, Now = first.now, After = first.after };
                if (parts.Count > 1) detail.Body = string.Join("\n", parts.Select(p => $"{p.name}: {p.shown}"));
                if (parts.Count > 1) detail.Gauge = RowIcon.None;
                return (row, detail);
            }
            case OfferKind.Upgrade:
            {
                var opt = o.Option!;
                var name = Words.Move(o.Move!);
                var text = Words.English(opt.Text);
                return (new MenuRow { Icon = RowIcon.Letter, Mark = opt.Option.ToString(), Text = $"{name} · Lv{opt.Level}", Sub = text },
                    new MenuDetail { Kicker = $"Lv{opt.Level} · {opt.Option}", Title = name, Seal = Words.Seal(o.Move!.Category), Body = text });
            }
            case OfferKind.PickMove:
            {
                var t = o.Move!;
                int next = _run.Player.LevelOf(t) + 1;
                var sub = Words.Of("word.options_next", "Its A and B come next.");
                return (new MenuRow { Icon = RowIcon.Seal, Mark = Words.Seal(t.Category), Text = Words.Move(t), Right = $"Lv{next}", Sub = sub },
                    new MenuDetail { Kicker = $"{Words.Category(t.Category)} · Lv{next}", Title = Words.Move(t), Seal = Words.Seal(t.Category), Body = sub });
            }
            case OfferKind.NewMove:
            {
                var t = o.Move!;
                var detail = TechniqueDetail(t);
                detail.Body += " " + Words.Of("word.goes_on_empty", "It goes on an empty button.");
                return (new MenuRow { Icon = RowIcon.Seal, Mark = Words.Seal(t.Category), Text = Words.Move(t), Sub = Words.CategoryDoes(t.Category) }, detail);
            }
            case OfferKind.ChooseUpgrade:
            {
                var text = Words.Of("word.level_choice", "Level up a technique of your choice.");
                return (new MenuRow { Icon = RowIcon.Letter, Mark = "+", Text = Words.Of("word.level_up", "Level up"), Sub = Words.Of("word.choose_which", "Choose which next.") },
                    new MenuDetail { Title = Words.Of("word.level_up", "Level up"), Body = text });
            }
            case OfferKind.Knack:
            {
                var k = o.Knack!;
                return (new MenuRow { Text = Words.Knack(k), Sub = Words.KnackText(k) },
                    new MenuDetail { Kicker = Words.Of("word.knack", "Knack"), Title = Words.Knack(k), Body = Words.KnackText(k) });
            }
            default:
                return (new MenuRow { Text = o.Kind.ToString() }, new MenuDetail());
        }
    }

    private void VerdictView(MenuView v)
    {
        v.Screen = MenuScreen.Verdict;
        bool lost = _run.Phase == RunPhase.Defeat;
        v.Page = lost ? Brand.Theme.Ink : Brand.Theme.Paper;
        v.Kicker = ChamberOf(_run.Chamber);
        v.Title = Words.Of(lost ? "word.defeat" : "word.victory");
        v.Notes.Add(lost ? string.Format(Words.Of("word.fell_in", "You fell in chamber {0}."), _run.Chamber)
            : string.Format(Words.Of("word.all_fall", "All {0} chambers fall."), _run.Sheet.Fights));
        if (_run.Player.Knacks.Count > 0)
            v.Notes.Add($"{Words.Of("word.knacks", "Knacks")}: {string.Join(", ", _run.Player.Knacks.Select(Words.Knack))}");
        FillPlaces(v);
        v.Prompts.Add(Choose("word.continue"));
    }

    // ------------------------------------------------------------------ the title's stage

    /// <summary>
    /// Each frame: on the title the hero stands alone on the Ink page (menus/01): the chamber, the floor and the opponent are
    /// hidden and the world's background is the Ink page's. Everything comes back as the title goes.
    /// </summary>
    private void TitleStage()
    {
        bool title = TitleUp;
        var back = title ? Brand.Paper.Ink : Brand.Paper.Paper;
        if (_world.BackgroundColor != back) _world.BackgroundColor = back;
        if (_room != null) _room.Visible = _roomOn && !title;
        if (_floor != null) _floor.Visible = !_roomOn && !title;
        if (title)
        {
            _opponent.Visible = false;
            _opponentShadow.Visible = false;
        }
        else if (!RunRoaming && !_opponent.Visible)
        {
            _opponent.Visible = true;
            _opponentShadow.Visible = true;
        }
    }

    /// <summary>The title's camera: in front of the hero, a little to their right, the whole figure in the middle of the screen.</summary>
    private static void TitleCamera(Vector3 me, Vector3 them, out Vector3 spot, out Vector3 look)
    {
        var front = (them - me) with { Y = 0 };
        if (front.LengthSquared() < 0.0001f) front = Vector3.Forward;
        look = me with { Y = 0.92f };
        spot = look + front.Normalized().Rotated(Vector3.Up, Mathf.DegToRad(-24f)) * 2.9f + Vector3.Up * 0.12f;
    }

    // ------------------------------------------------------------------ settings

    private static bool LoadFlag(string key)
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok && (bool)config.GetValue(SettingsSection, key, false);
    }

    private static void SaveFlag(string key, bool on)
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue(SettingsSection, key, on);
        config.Save(SettingsPath);
    }
}
