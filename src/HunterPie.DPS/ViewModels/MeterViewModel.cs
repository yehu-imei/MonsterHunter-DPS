using HunterPie.Core.Extensions;
using HunterPie.Core.Game.Enums;
using HunterPie.DPS.Config;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HunterPie.DPS.ViewModels;

public sealed class MeterViewModel(DpsOverlayConfig config) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public DpsOverlayConfig Config { get; } = config;

    public ObservableCollection<PlayerRowViewModel> Players { get; } = new();

    public double Width
    {
        get => Config.Width;
        set
        {
            double clamped = Math.Clamp(value, 190, 400);
            if (Math.Abs(Config.Width - clamped) < 0.1)
                return;

            Config.Width = clamped;
            Config.Save();
            OnPropertyChanged();
        }
    }

    public double Scale
    {
        get => Config.Scale;
        set
        {
            double clamped = Math.Clamp(Math.Round(value, 2), 0.6, 2.0);
            if (Math.Abs(Config.Scale - clamped) < 0.005)
                return;

            Config.Scale = clamped;
            Config.Save();
            OnPropertyChanged();
        }
    }

    public double Opacity
    {
        get => Config.Opacity;
        set
        {
            double clamped = Math.Clamp(Math.Round(value, 2), 0.25, 1.0);
            if (Math.Abs(Config.Opacity - clamped) < 0.005)
                return;

            Config.Opacity = clamped;
            Config.Save();
            OnPropertyChanged();
        }
    }

    public double BackgroundOpacity => Config.BackgroundOpacity;

    public double TimeElapsed
    {
        get;
        set => SetField(ref field, value);
    }

    public int Deaths
    {
        get;
        set => SetField(ref field, value);
    }

    public int MaxDeaths
    {
        get;
        set => SetField(ref field, value);
    }

    public bool InHuntingZone
    {
        get;
        set
        {
            if (SetField(ref field, value))
                OnPropertyChanged(nameof(ShouldShowMeter));
        }
    }

    public bool IsDesignMode
    {
        get;
        set
        {
            if (SetField(ref field, value))
                OnPropertyChanged(nameof(ShouldShowMeter));
        }
    }

    public bool IsPreviewMode
    {
        get;
        set
        {
            if (SetField(ref field, value))
                OnPropertyChanged(nameof(ShouldShowMeter));
        }
    }

    public bool IsOverlayVisible
    {
        get;
        set
        {
            if (SetField(ref field, value))
                OnPropertyChanged(nameof(ShouldShowMeter));
        }
    } = true;

    public bool ShouldShowMeter =>
        IsOverlayVisible && (InHuntingZone || IsDesignMode || IsPreviewMode);

    public void SortPlayers() => Players.SortInPlace(p => p.Damage);

    public void ApplyPlayerDisplayOptions()
    {
        foreach (PlayerRowViewModel player in Players)
        {
            player.IsVisible = !Config.ShowOnlySelf || player.IsUser;
            player.BlurNames = Config.BlurNames;
            player.HighlightMyself = Config.HighlightMyself;
        }
    }

    public void LoadPreviewSample()
    {
        Players.Clear();
        TimeElapsed = 263;
        Deaths = 0;
        MaxDeaths = 0;

        Players.Add(new PlayerRowViewModel
        {
            Name = "夜会美",
            MasterRank = 213,
            Weapon = Weapon.Longsword,
            Damage = 24850,
            DPS = 94.5,
            Percentage = 46.23,
            BarColorHex = Config.ColorSelf,
            IsIncreasing = true,
            IsUser = true
        });
        Players.Add(new PlayerRowViewModel
        {
            Name = "猎人A",
            MasterRank = 185,
            Weapon = Weapon.Bow,
            Damage = 16920,
            DPS = 64.3,
            Percentage = 31.48,
            BarColorHex = Config.ColorSlot1,
            IsIncreasing = false,
            IsUser = false
        });
        Players.Add(new PlayerRowViewModel
        {
            Name = "猎人B",
            MasterRank = 142,
            Weapon = Weapon.ChargeBlade,
            Damage = 11980,
            DPS = 45.6,
            Percentage = 22.29,
            BarColorHex = Config.ColorSlot2,
            IsIncreasing = true,
            IsUser = false
        });

        ApplyPlayerDisplayOptions();
        IsPreviewMode = true;
    }

    public void ClearPreview()
    {
        if (!IsPreviewMode)
            return;

        IsPreviewMode = false;
        Players.Clear();
        TimeElapsed = 0;
        Deaths = 0;
        MaxDeaths = 0;
    }

    private bool SetField<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
            return false;

        storage = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
