using System.ComponentModel;
using System.Text.RegularExpressions;
using Avalonia.Media;
using Spruce.Core.Storage;

namespace Spruce.Linux.Workspace;

/// <summary>One tile in the gallery. Its thumbnail is loaded only while the tile is near the viewport.</summary>
public sealed partial class CaptureViewModel : INotifyPropertyChanged
{
    private enum LoadState { None, Loading, Loaded }

    private readonly WorkspaceStore store;
    private readonly Action selectionChanged;
    private LoadState state;
    private bool wanted;
    private bool recheck;
    private int pixelWidth;
    private int pixelHeight;
    private long sizeStamp;
    private IImage? thumbnail;
    private bool isSelected;
    private bool isRenaming;
    private bool isFirstInGroup;
    private int groupCount;
    public bool IsBusy { get; set; }
    private string editText = "";

    public CaptureViewModel(CaptureItem item, string groupLabel, WorkspaceStore store, Action selectionChanged)
    {
        Id = item.Id;
        ImagePath = item.ImagePath;
        TakenAt = item.TakenAt;
        HasSidecar = item.HasSidecar;
        GroupLabel = groupLabel;
        this.store = store;
        this.selectionChanged = selectionChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }
    public string ImagePath { get; private set; }
    public DateTimeOffset TakenAt { get; private set; }
    public bool HasSidecar { get; private set; }
    public string GroupLabel { get; private set; }

    /// <summary>The tile starts a date group (the list shows the header above it). Set by the view model after filtering.</summary>
    public bool IsFirstInGroup
    {
        get => isFirstInGroup;
        set
        {
            if (isFirstInGroup == value) return;
            isFirstInGroup = value;
            Raise(nameof(IsFirstInGroup));
        }
    }

    /// <summary>How many tiles the group has; only read on its first tile.</summary>
    public int GroupCount
    {
        get => groupCount;
        set
        {
            if (groupCount == value) return;
            groupCount = value;
            Raise(nameof(GroupCount));
        }
    }

    /// <summary>"14h22_31" for ids following the timestamp scheme, the whole id for renamed captures.</summary>
    public string Caption => TimedId().Match(Id) is { Success: true } m ? m.Groups[1].Value : Id;

    public string ToolTipText
    {
        get
        {
            var text = Id;
            if (pixelWidth > 0) text += $"\n{pixelWidth} × {pixelHeight} px";
            if (HasSidecar) text += "\nbearbeitet, weiter editierbar";
            return text;
        }
    }

    public IImage? Thumbnail
    {
        get => thumbnail;
        private set
        {
            if (ReferenceEquals(thumbnail, value)) return;
            thumbnail = value;
            Raise(nameof(Thumbnail));
        }
    }

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (isSelected == value) return;
            isSelected = value;
            Raise(nameof(IsSelected));
            selectionChanged();
        }
    }

    public bool IsRenaming
    {
        get => isRenaming;
        set
        {
            if (isRenaming == value) return;
            isRenaming = value;
            Raise(nameof(IsRenaming));
        }
    }

    public string EditText
    {
        get => editText;
        set
        {
            if (editText == value) return;
            editText = value;
            Raise(nameof(EditText));
        }
    }

    /// <summary>The list was reloaded: take over new facts and re-check the thumbnail against the file on disk.</summary>
    public void Update(CaptureItem item, string groupLabel)
    {
        ImagePath = item.ImagePath;
        TakenAt = item.TakenAt;
        if (HasSidecar != item.HasSidecar)
        {
            HasSidecar = item.HasSidecar;
            Raise(nameof(HasSidecar));
            Raise(nameof(ToolTipText));
        }
        if (GroupLabel != groupLabel)
        {
            GroupLabel = groupLabel;
            Raise(nameof(GroupLabel));
        }
        recheck = true;
    }

    /// <summary>Starts loading when needed; the returned task completes when the tile shows its final picture.</summary>
    public async Task RequestThumbnailAsync()
    {
        wanted = true;
        if (state == LoadState.Loading || (state == LoadState.Loaded && !recheck)) return;
        state = LoadState.Loading;
        recheck = false;
        try
        {
            var data = await ThumbnailLoader.LoadAsync(store, Id, ImagePath, () => wanted);
            if (data is null || !wanted)
            {
                state = LoadState.None;
                return;
            }
            Thumbnail = data.Image;
            state = LoadState.Loaded;
            if (recheck && wanted) await RequestThumbnailAsync(); // the file changed again while loading
        }
        catch (Exception ex)
        {
            AppLog.Error($"Vorschaubild für {Id} fehlgeschlagen", ex);
            state = LoadState.None;
        }
    }

    /// <summary>Reads the pixel size (header only) when the tooltip opens; re-reads when the file changed.</summary>
    public async Task LoadSizeAsync()
    {
        long stamp;
        try
        {
            stamp = System.IO.File.GetLastWriteTimeUtc(ImagePath).Ticks;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            return;
        }
        if (stamp == sizeStamp) return;
        var (w, h) = await ThumbnailLoader.ReadPngSizeAsync(ImagePath);
        sizeStamp = stamp;
        pixelWidth = w;
        pixelHeight = h;
        Raise(nameof(ToolTipText));
    }

    /// <summary>The tile left the viewport: give the picture back (the LRU cache keeps recent ones).</summary>
    public void ReleaseThumbnail()
    {
        wanted = false;
        if (state != LoadState.Loaded) return;
        Thumbnail = null;
        state = LoadState.None;
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}_(.+)$")]
    private static partial Regex TimedId();
}
