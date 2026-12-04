using HunterPie.Core.Architecture.Events;
using HunterPie.Core.Client;
using HunterPie.Core.Client.Configuration.Enums;
using HunterPie.Core.Crypto;
using HunterPie.Core.Domain.Cache;
using HunterPie.Core.Domain.Mapper;
using HunterPie.Core.Domain.Mapper.Internal;
using HunterPie.Core.Domain.Process.Events;
using HunterPie.Core.Domain.Process.Internal;
using HunterPie.Core.Domain.Process.Service;
using HunterPie.Core.Game;
using HunterPie.Core.Game.Entity.Game.Quest;
using HunterPie.Core.Game.Entity.Party;
using HunterPie.Core.Game.Enums;
using HunterPie.Core.Game.Events;
using HunterPie.Core.Observability.Logging;
using HunterPie.Core.Zip.Service;
using HunterPie.DI;
using HunterPie.DI.Module;
using HunterPie.DI.Registry;
using HunterPie.DPS.Config;
using HunterPie.DPS.ViewModels;
using HunterPie.Integrations;
using HunterPie.Integrations.Datasources.MonsterHunterRise.Services;
using HunterPie.Integrations.Services;
using HunterPie.Platforms.Windows;
using System.Collections.Concurrent;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;

namespace HunterPie.DPS.Services;

/// <summary>
/// Lightweight orchestrator that connects HunterPie process/memory scanners directly to MeterViewModel.
/// </summary>
internal sealed class DpsEngine : IDisposable
{
    private sealed class TrackedMember(PlayerRowViewModel row)
    {
        public PlayerRowViewModel Row { get; } = row;
        public double JoinedAt { get; set; }
        public double FirstHitAt { get; set; } = -1;
    }

    private readonly ILogger _logger = LoggerFactory.Create();
    private readonly Dispatcher _dispatcher;
    private readonly DpsOverlayConfig _config;
    private readonly MeterViewModel _meter;
    private readonly LiteScanService _scanService;
    private readonly LiteLocalizationRepository _localization;
    private readonly LiteHotkeyService _hotkeyService;

    private IControllableWatcherService? _watcher;
    private IGameContextService? _contextService;
    private Context? _context;
    private CancellationTokenSource? _scanCts;
    private bool _questEndedSnapshotActive;

    private readonly ConcurrentDictionary<IPartyMember, TrackedMember> _members = new();

    public DpsEngine(
        Dispatcher dispatcher,
        DpsOverlayConfig config,
        MeterViewModel meter,
        LiteHotkeyService hotkeyService)
    {
        _dispatcher = dispatcher;
        _config = config;
        _meter = meter;
        _hotkeyService = hotkeyService;
        _scanService = new LiteScanService(() => _config.PollingRateMs);
        _localization = new LiteLocalizationRepository();
    }

    public void Start()
    {
        RegisterMappers();
        RegisterDependencies();

        _watcher = DependencyContainer.Get<IControllableWatcherService>();
        _contextService = DependencyContainer.Get<IGameContextService>();

        _watcher.ProcessStart += OnProcessStart;
        _watcher.ProcessExit += OnProcessExit;
        _watcher.Start();
    }

    private static void RegisterMappers()
    {
        MapFactory.Add(new GameTypeToGameProcessMapper());
        MapFactory.Add(new GameProcessToGameTypeMapper());
        MapFactory.Add(new XmlNodeToAbnormalityDefinitionMapper(new MHRAbnormalityFlagTypeParser()));
        MapFactory.Add(new XmlNodeToMonsterDefinitionMapper());
        MapFactory.Add(new XmlNodeToMonsterPartDefinitionMapper());
        MapFactory.Add(new XmlNodeToMonsterSizeDefinitionMapper());
        MapFactory.Add(new XmlNodeToAilmentDefinitionMapper());
    }

    private void RegisterDependencies()
    {
        var registry = new DependencyRegistry();

        Assembly[] coreAssemblies =
        [
            typeof(ClientInfo).Assembly,
            typeof(IntegrationsModule).Assembly,
            typeof(WindowsPlatformModule).Assembly
        ];

        IEnumerable<IDependencyModule> modules = coreAssemblies
            .SelectMany(asm => asm.GetTypes())
            .Where(t => typeof(IDependencyModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            .Select(Activator.CreateInstance)
            .Cast<IDependencyModule>();

        foreach (IDependencyModule module in modules)
            module.Register(registry);

        registry
            .WithSingle(_ => _dispatcher)
            .WithSingle(_ => System.Windows.Application.Current)
            .WithSingle(_ => ClientConfig.Config)
            .WithSingle(_ => _scanService)
            .WithSingle(_ => _localization)
            .WithSingle(_ => _hotkeyService)
            .WithSingle<CryptoService>()
            .WithFactory<InMemoryAsyncCache>()
            .WithFactory<CompressorService>();

        DependencyContainer.SetRegistry(registry);
    }

    private async void OnProcessStart(object? sender, ProcessEventArgs e)
    {
        if (_contextService is null)
            return;

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();

        try
        {
            _context = _contextService.Get(e.Game);
            await NativeSupportHelper.InitializeIfNeededAsync(_context);

            await _dispatcher.InvokeAsync(() =>
            {
                _meter.ClearPreview();
                HookGameEvents(_context);
                SyncInitialState(_context);
            });

            _scanService.Start(_scanCts.Token);
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to initialize game context: {ex}");
        }
    }

    private async void OnProcessExit(object? sender, EventArgs e)
    {
        if (_scanCts is not null)
        {
            await _scanCts.CancelAsync();
            _scanCts.Dispose();
            _scanCts = null;
        }

        await _dispatcher.InvokeAsync(() =>
        {
            if (_context is not null)
                UnhookGameEvents(_context);

            _members.Clear();
            _meter.Players.Clear();
            _meter.TimeElapsed = 0;
            _meter.Deaths = 0;
            _meter.MaxDeaths = 0;
            _meter.InHuntingZone = false;
            _questEndedSnapshotActive = false;
        });

        _context?.Dispose();
        _context = null;
        SmartEventsTracker.DisposeEvents();
    }

    private void HookGameEvents(Context context)
    {
        context.Game.Player.Party.OnMemberJoin += OnMemberJoin;
        context.Game.Player.Party.OnMemberLeave += OnMemberLeave;
        context.Game.Player.OnVillageEnter += OnVillageStateUpdate;
        context.Game.Player.OnVillageLeave += OnVillageStateUpdate;
        context.Game.Player.OnStageUpdate += OnStageUpdate;
        context.Game.OnTimeElapsedChange += OnTimeElapsedChange;
        context.Game.OnQuestStart += OnQuestStart;
        context.Game.OnQuestEnd += OnQuestEnd;

        if (context.Game.Quest is { } quest)
            quest.OnDeathCounterChange += OnDeathCounterChange;
    }

    private void UnhookGameEvents(Context context)
    {
        context.Game.Player.Party.OnMemberJoin -= OnMemberJoin;
        context.Game.Player.Party.OnMemberLeave -= OnMemberLeave;
        context.Game.Player.OnVillageEnter -= OnVillageStateUpdate;
        context.Game.Player.OnVillageLeave -= OnVillageStateUpdate;
        context.Game.Player.OnStageUpdate -= OnStageUpdate;
        context.Game.OnTimeElapsedChange -= OnTimeElapsedChange;
        context.Game.OnQuestStart -= OnQuestStart;
        context.Game.OnQuestEnd -= OnQuestEnd;

        if (context.Game.Quest is { } quest)
            quest.OnDeathCounterChange -= OnDeathCounterChange;

        foreach (IPartyMember member in _members.Keys.ToArray())
            RemoveMember(member);
    }

    private void SyncInitialState(Context context)
    {
        _questEndedSnapshotActive = false;
        _meter.InHuntingZone = context.Game.Player.InHuntingZone || context.Game.Quest is not null;
        _meter.MaxDeaths = context.Game.Quest?.MaxDeaths ?? 0;
        _meter.Deaths = context.Game.Quest?.Deaths ?? 0;
        _meter.TimeElapsed = context.Game.TimeElapsed;

        foreach (IPartyMember member in context.Game.Player.Party.Members)
            AddMember(member);

        RefreshMetrics();
    }

    private void OnQuestStart(object? sender, IQuest quest)
    {
        _dispatcher.BeginInvoke(() =>
        {
            _questEndedSnapshotActive = false;
            ClearAllMembers();

            if (_context is not null)
            {
                foreach (IPartyMember member in _context.Game.Player.Party.Members)
                    AddMember(member);
            }

            quest.OnDeathCounterChange += OnDeathCounterChange;
            _meter.MaxDeaths = quest.MaxDeaths;
            _meter.Deaths = quest.Deaths;
            _meter.InHuntingZone = true;
            RefreshMetrics();
        });
    }

    private void OnQuestEnd(object? sender, QuestEndEventArgs e)
    {
        _dispatcher.BeginInvoke(() =>
        {
            foreach (IPartyMember member in _members.Keys)
            {
                member.OnDamageDealt -= OnDamageDealt;
                member.OnWeaponChange -= OnWeaponChange;
            }

            _meter.TimeElapsed = e.TimeElapsed.TotalSeconds;
            RefreshMetrics();
            _questEndedSnapshotActive = true;
        });
    }

    private void OnStageUpdate(object? sender, EventArgs e)
    {
        if (_context is null || _context.Game.Quest is not null)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_context is null)
                return;

            _questEndedSnapshotActive = false;
            ClearAllMembers();

            foreach (IPartyMember member in _context.Game.Player.Party.Members)
                AddMember(member);

            _meter.MaxDeaths = 0;
            _meter.Deaths = 0;
            _meter.InHuntingZone = _context.Game.Player.InHuntingZone;
            RefreshMetrics();
        });
    }

    private void OnVillageStateUpdate(object? sender, EventArgs e)
    {
        if (_context is null)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_context is null)
                return;

            bool visible = _context.Game.Player.InHuntingZone || _context.Game.Quest is not null;
            _meter.InHuntingZone = visible;
            if (!visible)
                _questEndedSnapshotActive = false;
        });
    }

    private void OnDeathCounterChange(object? sender, CounterChangeEventArgs e)
    {
        _dispatcher.BeginInvoke(() =>
        {
            _meter.MaxDeaths = e.Max;
            _meter.Deaths = e.Current;
        });
    }

    private void OnTimeElapsedChange(object? sender, TimeElapsedChangeEventArgs e)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_questEndedSnapshotActive)
                return;

            const double precision = 0.5;
            double lastBucket = _meter.TimeElapsed % precision;
            double newBucket = e.TimeElapsed % precision;

            _meter.TimeElapsed = e.TimeElapsed;

            if (newBucket < lastBucket || e.IsTimerReset)
            {
                RefreshMetrics();
                _meter.SortPlayers();
            }
        });
    }

    private void OnMemberJoin(object? sender, IPartyMember member) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_questEndedSnapshotActive)
                return;

            AddMember(member);
            RefreshMetrics();
        });

    private void OnMemberLeave(object? sender, IPartyMember member) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_questEndedSnapshotActive)
                return;

            RemoveMember(member);
            RefreshMetrics();
        });

    private void OnWeaponChange(object? sender, IPartyMember member)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_members.TryGetValue(member, out TrackedMember? tracked))
                tracked.Row.Weapon = member.Weapon;
        });
    }

    private void OnDamageDealt(object? sender, IPartyMember member)
    {
        if (member.Damage <= 0)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_questEndedSnapshotActive || !_members.TryGetValue(member, out TrackedMember? tracked))
                return;

            if (tracked.FirstHitAt < 0)
                tracked.FirstHitAt = _context?.Game.TimeElapsed ?? _meter.TimeElapsed;

            tracked.Row.Damage = member.Damage;
        });
    }

    private void AddMember(IPartyMember member)
    {
        bool supportedType = member.Type == MemberType.Player
            || (_config.IncludeCompanions && member.Type == MemberType.Companion);

        if (!supportedType || _members.ContainsKey(member))
            return;

        int? colorSlot = member.Type == MemberType.Player ? member.Slot : null;
        string colorHex = _config.ResolveColor(colorSlot, member.IsMyself);

        var row = new PlayerRowViewModel
        {
            Name = member.Name,
            MasterRank = member.MasterRank,
            Weapon = member.Weapon,
            Damage = member.Damage,
            BarColorHex = colorHex,
            IsUser = member.IsMyself,
            IsVisible = !_config.ShowOnlySelf || member.IsMyself,
            BlurNames = _config.BlurNames,
            HighlightMyself = _config.HighlightMyself
        };

        double elapsed = _context?.Game.TimeElapsed ?? _meter.TimeElapsed;
        var tracked = new TrackedMember(row)
        {
            JoinedAt = elapsed,
            FirstHitAt = member.Damage > 0 ? elapsed : -1
        };

        if (!_members.TryAdd(member, tracked))
            return;

        _meter.Players.Add(row);
        member.OnDamageDealt += OnDamageDealt;
        member.OnWeaponChange += OnWeaponChange;
    }

    private void RemoveMember(IPartyMember member)
    {
        member.OnDamageDealt -= OnDamageDealt;
        member.OnWeaponChange -= OnWeaponChange;

        if (_members.Remove(member, out TrackedMember? tracked))
            _meter.Players.Remove(tracked.Row);
    }

    private void ClearAllMembers()
    {
        foreach (IPartyMember member in _members.Keys.ToArray())
            RemoveMember(member);
    }

    private void RefreshMetrics()
    {
        double totalDamage = _members.Keys.Sum(m => (double)m.Damage);

        foreach ((IPartyMember member, TrackedMember tracked) in _members)
        {
            tracked.Row.Name = member.Name;
            tracked.Row.MasterRank = member.MasterRank;
            tracked.Row.Damage = member.Damage;
            tracked.Row.Percentage = totalDamage > 0 ? member.Damage / totalDamage * 100.0 : 0.0;

            double duration = _config.DpsStrategy switch
            {
                DPSCalculationStrategy.RelativeToQuest => _meter.TimeElapsed,
                DPSCalculationStrategy.RelativeToJoin => _meter.TimeElapsed - Math.Min(_meter.TimeElapsed, tracked.JoinedAt),
                DPSCalculationStrategy.RelativeToFirstHit => tracked.FirstHitAt < 0
                    ? 1
                    : _meter.TimeElapsed - Math.Min(_meter.TimeElapsed, tracked.FirstHitAt),
                _ => _meter.TimeElapsed
            };
            duration = Math.Max(1.0, duration);

            double newDps = member.Damage / duration;
            tracked.Row.IsIncreasing = newDps > tracked.Row.DPS;
            tracked.Row.DPS = newDps;
        }
    }

    public void Dispose()
    {
        if (_watcher is not null)
        {
            _watcher.ProcessStart -= OnProcessStart;
            _watcher.ProcessExit -= OnProcessExit;
        }

        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanService.Dispose();
        _context?.Dispose();
        (_watcher as IDisposable)?.Dispose();
    }
}
