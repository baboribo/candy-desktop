using System.Text.Json;
using Candy.Desktop.Logic;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays.Music;
using osu.Game.Graphics.UserInterface;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osuTK;

namespace Candy.Desktop.UI;

public partial class PlaylistsView : CompositeDrawable
{
    private readonly MusicSession session;
    private readonly PlaylistLibrary library;
    private readonly FillFlowContainer body = new()
    {
        RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical,
        Padding = new MarginPadding { Left = 30, Right = 30, Top = 18, Bottom = 30 }, Spacing = new Vector2(0, 6)
    };
    private readonly OsuScrollContainer scroll;
    private readonly List<(Song Song, ListRow Row)> songRows = [];
    private TextureStore textures = null!;
    private SpriteText status = null!;
    private NameBox? editor;
    private string feedback = "";
    private Guid? selected;
    private PlaylistOverlay? trackList;
    private IReadOnlyList<Song> trackListSongs = [];
    private string? highlightedSong;
    private bool editingTracks;
    private Song? pending;
    private bool renaming, deleting, ready;

    public PlaylistsView(MusicSession session, PlaylistLibrary playlists)
    {
        this.session = session;
        library = playlists;
        RelativeSizeAxes = Axes.Both;
        Masking = true;
        InternalChildren =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#201923").Opacity(.87f) },
            scroll = new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both, ScrollbarOverlapsContent = true, Child = body
            }
        ];
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore store) => textures = store;

    protected override void LoadComplete()
    {
        base.LoadComplete();
        ready = true;
        session.Changed += UpdatePlaying;
        library.Refresh();
        feedback = library.LoadError ?? "";
        Render(true);
    }

    public void ChooseDestination(Song song)
    {
        pending = song;
        selected = null;
        feedback = "";
        renaming = deleting = false;
        if (ready) Render(true);
    }

    private void Render(bool top = false)
    {
        editor = null;
        trackList = null;
        trackListSongs = [];
        body.Clear();
        songRows.Clear();
        var list = library.Lists.FirstOrDefault(p => p.Id == selected);
        if (list == null) selected = null;
        int revealIndex = 0;
        void AddRow(ListRow row)
        {
            body.Add(row);
            if (top) row.FadeTo(.02f).Delay(Math.Min(revealIndex++, 7) * 22).FadeIn(230, Easing.OutQuint);
        }

        if (list == null)
        {
            body.Add(Header(pending == null ? "내 플레이리스트" : "플레이리스트에 담기",
                pending == null ? $"이 기기에 저장됨  ·  {library.Lists.Count}개" : $"{pending.Title}  ·  {pending.Artist}",
                pending ?? library.Lists.SelectMany(p => p.Songs).FirstOrDefault()));
            body.Add(NameEditor("", "새 플레이리스트 이름", pending == null ? "만들기" : "만들고 담기", create));
        }
        else
        {
            var back = new ContentButton("모든 플레이리스트", FontAwesome.Solid.ArrowLeft, () => { selected = null; ResetDetail(); }, false)
                { Size = new Vector2(179, 32) };
            body.Add(back);
            body.Add(Header(list.Name, $"{list.Songs.Count}곡  ·  이 기기에 저장됨", list.Songs.FirstOrDefault()));
            if (renaming) body.Add(NameEditor(list.Name, "플레이리스트 이름", "저장", rename));
            else if (deleting)
            {
                var confirm = Line($"‘{list.Name}’ 플레이리스트를 삭제할까요?", 19, Look.Light);
                confirm.AllowMultiline = true;
                confirm.Truncate = false;
                body.Add(confirm);
                var choices = Buttons();
                choices.Add(Button("삭제", FontAwesome.Solid.TrashAlt, () => attempt(() =>
                {
                    library.Delete(list.Id); selected = null; deleting = false; feedback = "플레이리스트를 삭제했습니다."; Render(true);
                }), 92));
                choices.Add(Button("취소", FontAwesome.Solid.Times, () => { deleting = false; Render(); }, 86));
                body.Add(choices);
            }
            else
            {
                var controls = Buttons();
                controls.Add(Button("재생", FontAwesome.Solid.Play, () =>
                {
                    if (list.Songs.Count == 0) Notice("먼저 플레이리스트에 곡을 담아 주세요.");
                    else session.Play(list.Songs[0], list.Songs);
                }, 89, true));
                controls.Add(Button("현재 곡 담기", FontAwesome.Solid.Plus, () => addSongs(session.Current == null ? [] : [session.Current]), 139));
                controls.Add(Button("대기열 담기", FontAwesome.Solid.LayerGroup, () =>
                    addSongs(session.Current == null ? session.Queue : session.Queue.Prepend(session.Current)), 134));
                if (list.Songs.Count > 0)
                    controls.Add(Button(editingTracks ? "편집 완료" : "곡 편집", editingTracks ? FontAwesome.Solid.Check : FontAwesome.Solid.ListOl,
                        () => { editingTracks = !editingTracks; Render(); }, 115));
                controls.Add(new IconControl(FontAwesome.Solid.Pen, "이름 변경", () => { renaming = true; feedback = ""; Render(true); focusEditor(); }, 38));
                controls.Add(new IconControl(FontAwesome.Regular.TrashAlt, "플레이리스트 삭제", () => { deleting = true; feedback = ""; Render(true); }, 38));
                body.Add(controls);
            }
        }
        status = Line(feedback, 16, Look.Pink);
        status.AllowMultiline = true;
        status.Truncate = false;
        status.Alpha = string.IsNullOrEmpty(feedback) ? 0 : 1;
        body.Add(status);

        if (list == null)
        {
            foreach (var item in library.Lists)
            {
                var row = new ListRow(() => selectList(item));
                if (item.Songs.Count > 0) row.Add(new ContentCover(textures, item.Songs[0]) { Size = new Vector2(44), Position = new Vector2(10, 7) });
                else row.Add(iconAt(FontAwesome.Solid.ListUl, 22, 21, 18, Look.Pink));
                row.SetMetadata(item.Name, $"{item.Songs.Count}곡", 67, 55);
                row.Add(new IconControl(pending == null ? FontAwesome.Solid.ChevronRight : FontAwesome.Solid.Plus,
                    pending == null ? "플레이리스트 열기" : "이 목록에 담기", () => selectList(item), 32, 14)
                    { Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -9 });
                AddRow(row);
            }
            if (library.Lists.Count == 0 && pending != null) body.Add(Line("새 목록을 만들면 선택한 곡을 함께 담습니다.", 17, Look.Muted));
        }
        else
        {
            if (list.Songs.Count == 0) body.Add(Line("현재 곡이나 재생 대기열을 담아 보세요.", 17, Look.Muted));
            if (list.Songs.Count > 0 && !editingTracks)
            {
                var section = new SectionHeader("수록곡");
                var knownDuration = TimeSpan.FromSeconds(list.Songs.Sum(song => Math.Max(0, song.Seconds)));
                section.DetailsText.Value = knownDuration.TotalSeconds > 0
                    ? $"{list.Songs.Count}곡 · {(int)knownDuration.TotalMinutes}:{knownDuration.Seconds:00}"
                    : $"{list.Songs.Count}곡";
                body.Add(section);
                trackListSongs = list.Songs;
                trackList = new PlaylistOverlay { RelativeSizeAxes = Axes.Both };
                body.Add(new Container
                {
                    RelativeSizeAxes = Axes.X, Height = Math.Clamp(list.Songs.Count * 20 + 20, 40, PlaylistOverlay.PLAYLIST_HEIGHT),
                    Child = trackList
                });
                trackList.Show();
                refreshListeningList();
            }

            for (int i = 0; editingTracks && i < list.Songs.Count; i++)
            {
                var song = list.Songs[i];
                var row = new ListRow(() => session.Play(song, list.Songs));
                row.Add(new ContentCover(textures, song) { Size = new Vector2(44), Position = new Vector2(8, 7) });
                row.SetMetadata(song.Title, song.Artist, 67, 118);
                songRows.Add((song, row));
                if (i > 0) row.Add(new ContentRowAction(FontAwesome.Solid.ChevronUp, "한 칸 위로", () => moveSong(list.Id, song.Id, -1), -74));
                if (i + 1 < list.Songs.Count) row.Add(new ContentRowAction(FontAwesome.Solid.ChevronDown, "한 칸 아래로", () => moveSong(list.Id, song.Id, 1), -39));
                row.Add(new ContentRowAction(FontAwesome.Solid.Times, "플레이리스트에서 제거", () => attempt(() =>
                {
                    library.Remove(list.Id, song.Id); feedback = $"‘{song.Title}’ 곡을 목록에서 제거했습니다."; Render();
                }), -3));
                AddRow(row);
            }
            UpdatePlaying();
        }
        if (top)
        {
            scroll.ScrollTo(0, false);
            body.FadeInFromZero(200, Easing.OutQuint);
            body.MoveToX(14).MoveToX(0, 300, Easing.OutQuint);
        }
    }

    private void moveSong(Guid id, string songId, int offset) => attempt(() =>
    {
        library.Move(id, songId, offset); feedback = ""; Render();
    });

    private Container Header(string name, string metadata, Song? art)
    {
        var headline = Line(name, 36, Look.Light, true);
        headline.Y = 14;
        var info = Line(metadata, 16, Look.Muted);
        info.Y = 60;
        var badge = new Container
        {
            Size = new Vector2(76, 71), X = 14, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft,
            Masking = true, CornerRadius = 4, Shear = new Vector2(.2f, 0), Child = Look.Fill("#644058")
        };
        if (art != null)
            badge.Add(new ContentCover(textures, art) { RelativeSizeAxes = Axes.Both, Shear = new Vector2(-.2f, 0) });
        else
        {
            var mark = Look.Icon(FontAwesome.Solid.LayerGroup, 30, "#FFB2D4");
            mark.Anchor = mark.Origin = Anchor.Centre;
            mark.Shear = new Vector2(-.2f, 0);
            badge.Add(mark);
        }
        var header = new Container
        {
            RelativeSizeAxes = Axes.X, Height = 93, Masking = true, CornerRadius = 5,
            Children =
            [
                new Box { RelativeSizeAxes = Axes.Both, Colour = ColourInfo.GradientHorizontal(Look.C("#543347"), Look.C("#2B222D")) },
                new Box { RelativeSizeAxes = Axes.Y, Width = 4, Colour = Look.C(Look.Pink) },
                badge,
                new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = 114, Right = 18 }, Children = [headline, info] }
            ]
        };
        return header;
    }

    private static SpriteText Line(string value, float size, string color, bool bold = false)
    {
        var text = Look.Text(value, size, color, bold);
        text.RelativeSizeAxes = Axes.X;
        text.Truncate = true;
        return text;
    }

    private static FillFlowContainer Buttons() => new()
    {
        RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Full,
        Spacing = new Vector2(7, 6), Margin = new MarginPadding { Top = 5 }
    };

    private static ContentButton Button(string label, IconUsage icon, Action action, float width, bool primary = false) =>
        new(label, icon, action, primary) { Size = new Vector2(width, 38) };

    private static SpriteIcon iconAt(IconUsage icon, int size, float x, float y, string color)
    {
        var result = Look.Icon(icon, size, color);
        result.Position = new Vector2(x, y);
        return result;
    }

    private Container NameEditor(string value, string placeholder, string label, Action submit)
    {
        editor = new NameBox
        {
            RelativeSizeAxes = Axes.Both, PlaceholderText = placeholder, Text = value, LengthLimit = 80,
            FontSize = 19, ReleaseFocusOnCommit = false
        };
        editor.OnCommit += (_, _) => submit();
        int reserve = renaming ? 165 : 140;
        var line = new Container { RelativeSizeAxes = Axes.X, Height = 48, Margin = new MarginPadding { Top = 5 } };
        line.Add(new Container
        {
            RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Right = reserve },
            Child = new Container
            {
                RelativeSizeAxes = Axes.Both, Masking = true, CornerRadius = 4,
                BorderThickness = 1, BorderColour = Look.C("#73556D"), Child = editor
            }
        });
        var save = Button(label, renaming ? FontAwesome.Solid.Check : FontAwesome.Solid.Plus, submit, renaming ? 91 : 130, true);
        save.Anchor = save.Origin = Anchor.CentreRight;
        save.X = renaming ? -62 : 0;
        line.Add(save);
        if (renaming)
            line.Add(new IconControl(FontAwesome.Solid.Times, "이름 변경 취소", () => { renaming = false; Render(); }, 38)
                { Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -6 });
        return line;
    }

    private void create() => attempt(() =>
    {
        if (editor == null) return;
        selected = library.Create(editor.Text, pending == null ? [] : [pending]);
        feedback = pending == null ? "" : $"‘{pending.Title}’ 곡을 담았습니다.";
        pending = null;
        Render(true);
    });

    private void rename() => attempt(() =>
    {
        if (editor == null || selected == null) return;
        library.Rename(selected.Value, editor.Text);
        renaming = false; feedback = "이름을 변경했습니다."; Render();
    });

    private void selectList(PersonalPlaylist list)
    {
        selected = list.Id;
        if (pending != null)
        {
            var song = pending;
            attempt(() =>
            {
                int count = library.Add(list.Id, [song]);
                feedback = count > 0 ? $"‘{song.Title}’ 곡을 담았습니다." : "이 곡은 이미 목록에 있습니다.";
                pending = null;
                Render(true);
            });
        }
        else ResetDetail();
    }

    private void addSongs(IEnumerable<Song> source) => attempt(() =>
    {
        if (selected == null) return;
        var songs = source.ToArray();
        if (songs.Length == 0) { Notice("담을 곡이 없습니다."); return; }
        int count = library.Add(selected.Value, songs);
        feedback = count == 0 ? "모두 이미 목록에 있는 곡입니다." : $"{count}곡을 담았습니다.";
        Render();
    });

    private void ResetDetail()
    {
        renaming = deleting = editingTracks = false;
        feedback = "";
        Render(true);
    }

    private void attempt(Action action)
    {
        try { action(); }
        catch (ArgumentException ex) { Notice(ex.Message); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Notice("플레이리스트를 저장하지 못했습니다. 파일 상태를 확인한 후 다시 시도해 주세요.");
        }
    }

    private void Notice(string message)
    {
        feedback = message;
        status.Text = message;
        status.FadeInFromZero(150);
    }

    private void focusEditor() => Scheduler.Add(() => { if (editor != null) GetContainingFocusManager()?.ChangeFocus(editor); });

    private void refreshListeningList()
    {
        highlightedSong = session.Current?.Id;
        var songs = trackListSongs;
        trackList?.SetEntries(songs.Select(song => new PlaylistEntry(song, () => session.Play(song, songs), song.Id == highlightedSong)));
    }

    private void UpdatePlaying()
    {
        if (highlightedSong != session.Current?.Id) refreshListeningList();
        foreach (var (song, row) in songRows)
            row.SetSelected(session.Current?.Id == song.Id);
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= UpdatePlaying;
        base.Dispose(isDisposing);
    }

    private partial class ListRow : ClickableContainer
    {
        private readonly Box highlight, activeRail, playGlow;
        private ClippedMarquee title = null!;
        private bool? selected;

        public ListRow(Action action)
        {
            Action = action;
            RelativeSizeAxes = Axes.X;
            Height = 59;
            Masking = true;
            CornerRadius = 4;
            Add(Look.Fill("#352A35"));
            Add(playGlow = new Box { RelativeSizeAxes = Axes.Both, Colour = ColourInfo.GradientHorizontal(Look.C("#78435E"), Look.C("#3D2D3C")), Alpha = 0 });
            Add(highlight = Look.Fill("#E7ACD0"));
            highlight.Alpha = 0;
            Add(activeRail = new Box { RelativeSizeAxes = Axes.Y, Width = 3, Colour = Look.C("#FFD982"), Alpha = 0 });
        }

        public void SetMetadata(string name, string meta, float left, float right)
        {
            title = new ClippedMarquee
            {
                Y = 6, AllowScrolling = false, InitialMoveDelay = 300,
                CreateContent = () => Look.Text(name, 20, "#FFFFFF", true)
            };
            var subtitle = Line(meta, 15, Look.Muted);
            subtitle.Y = 32;
            Add(new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = left, Right = right }, Children = [title, subtitle] });
        }

        public void SetSelected(bool active)
        {
            if (selected == active) return;
            selected = active;
            playGlow.FadeTo(active ? .72f : 0, 160, Easing.OutQuint);
            activeRail.FadeTo(active ? 1 : 0, 160, Easing.OutQuint);
            title.FadeColour(Look.C(active ? "#FFE2A5" : Look.Light), 100);
        }

        protected override bool OnHover(HoverEvent e)
        {
            title.AllowScrolling = true;
            highlight.FadeTo(.12f, 120, Easing.OutQuint);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            highlight.FadeOut(260, Easing.OutQuint);
            title.AllowScrolling = false;
            base.OnHoverLost(e);
        }

    }

    private partial class NameBox : BasicTextBox
    {
        public NameBox() => BackgroundFocused = BackgroundUnfocused = BackgroundCommit = Look.C("#352A35");
        protected override Drawable GetDrawableCharacter(char c) => Look.Text(c.ToString(), FontSize);
        protected override SpriteText CreatePlaceholder()
        {
            var text = Look.Text("", 19, Look.Muted);
            text.Anchor = text.Origin = Anchor.CentreLeft;
            return text;
        }
    }
}
