using HunterPie.Core.Game.Enums;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HunterPie.DPS.ViewModels;

public sealed class PlayerRowViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get;
        set => SetField(ref field, value);
    } = string.Empty;

    public int MasterRank
    {
        get;
        set => SetField(ref field, value);
    }

    public Weapon Weapon
    {
        get;
        set => SetField(ref field, value);
    }

    public int Damage
    {
        get;
        set => SetField(ref field, value);
    }

    public double DPS
    {
        get;
        set => SetField(ref field, value);
    }

    public double Percentage
    {
        get;
        set => SetField(ref field, value);
    }

    public string BarColorHex
    {
        get;
        set => SetField(ref field, value);
    } = "#FFA74FFF";

    public bool IsIncreasing
    {
        get;
        set => SetField(ref field, value);
    }

    public bool IsUser
    {
        get;
        set => SetField(ref field, value);
    }

    public bool IsVisible
    {
        get;
        set => SetField(ref field, value);
    } = true;

    public bool BlurNames
    {
        get;
        set => SetField(ref field, value);
    }

    public bool HighlightMyself
    {
        get;
        set => SetField(ref field, value);
    }

    private void SetField<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
            return;

        storage = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
