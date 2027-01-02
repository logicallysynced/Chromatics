using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions;
using Chromatics.Helpers;
using Chromatics.Layers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Actor = Sharlayan.Core.Enums.Actor;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using IBrush = Avalonia.Media.IBrush;
using SolidColorBrush = Avalonia.Media.SolidColorBrush;
using AvColor = Avalonia.Media.Color;
using LocService = Chromatics.Localization.LocalizationService;

namespace Chromatics.ViewModels.Mapping
{
    // Wraps a single Layer in MappingLayers. Mutations commit straight back
    // through MappingLayers.UpdateLayer so the VM and persistence stay in
    // sync without a separate save step per property.
    public sealed partial class LayerItemViewModel : ObservableObject, IDisposable
    {
        private readonly Layer _layer;
        private readonly Action<int> _onDelete;
        private readonly Action<int> _onCopy;
        private readonly Action<int> _onEdit;
        private readonly Action _onClearKeys;
        private readonly Action _onReverseKeys;
        private readonly Action _onUndoKeys;
        private readonly Action _onLayerStateChanged;
        private bool _suspendCommit;

        public int LayerId => _layer.layerID;
        public LayerType RootLayerType => _layer.rootLayerType;
        public Guid DeviceId => _layer.deviceGuid;

        // Base and Effect are structural - not user-addable, not user-removable,
        // not draggable. The UI uses this to hide/disable the corresponding
        // affordances (drag grip, delete, copy).
        public bool IsLocked => _layer.rootLayerType != LayerType.DynamicLayer;
        public bool IsDraggable => !IsLocked;

        // Effect layers don't expose any user-selectable variant - their combo
        // is hidden entirely in the card and the badge itself carries the name.
        // Base layers keep their combo (user picks a BaseLayerType variant);
        // Dynamic layers are fully editable.
        public bool IsTypeEditable => _layer.rootLayerType != LayerType.EffectLayer;
        public bool IsTypeComboVisible => _layer.rootLayerType != LayerType.EffectLayer;

        // Edit / key-pick doesn't apply to Base or Effect layers because those
        // always span every LED on the device. Hide the pencil button on them.
        public bool IsEditButtonVisible => _layer.rootLayerType == LayerType.DynamicLayer;

        // Shown inside the accent badge. Dynamic layers show the stacking
        // index; structural layers spell their role out because the "number"
        // is effectively fixed (1 for base, max for effect) and not useful.
        public string BadgeText => _layer.rootLayerType switch
        {
            LayerType.BaseLayer   => LocService.Instance["Base Layer"],
            LayerType.EffectLayer => LocService.Instance["Effect Layer"],
            _ => ZIndex.ToString()
        };

        public Color AccentColor { get; }
        public IBrush AccentBrush { get; }
        public IReadOnlyList<LayerTypeOption> TypeOptions { get; private set; }
        public IReadOnlyList<LayerModeOption> ModeOptions { get; private set; }

        [ObservableProperty] private bool _isEnabled;
        [ObservableProperty] private int _zIndex;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(SelectedMode))] private LayerModes _mode;
        [ObservableProperty] private bool _allowBleed;

        // Visual state only - owned by MappingViewModel, which toggles it so
        // exactly one layer is in edit mode at a time.
        [ObservableProperty] private bool _isEditing;

        // True when the user has clicked this layer card to highlight its key
        // assignments on the virtual device. Set by MappingViewModel.SelectLayer.
        [ObservableProperty] private bool _isSelected;

        // Drag-reorder state flipped by LayerListView during DoDragDrop.
        // `IsDragging` dims the source card; `IsDropTargetAbove/Below` paints
        // the accent insertion indicator above or below a hovered target.
        // Cleared when the drag ends; no persistence.
        [ObservableProperty] private bool _isDragging;
        [ObservableProperty] private bool _isDropTargetAbove;
        [ObservableProperty] private bool _isDropTargetBelow;

        public LayerItemViewModel(Layer layer, Action<int> onEdit, Action<int> onCopy, Action<int> onDelete,
                                  Action onClearKeys = null, Action onReverseKeys = null, Action onUndoKeys = null,
                                  Action onLayerStateChanged = null)
        {
            _layer = layer;
            _onEdit = onEdit;
            _onCopy = onCopy;
            _onDelete = onDelete;
            _onClearKeys = onClearKeys;
            _onReverseKeys = onReverseKeys;
            _onUndoKeys = onUndoKeys;
            _onLayerStateChanged = onLayerStateChanged;

            AccentColor = (Color)EnumExtensions.GetAttribute<DefaultValueAttribute>(layer.rootLayerType).Value;
            AccentBrush = new SolidColorBrush(AvColor.FromArgb(AccentColor.A, AccentColor.R, AccentColor.G, AccentColor.B));
            TypeOptions = BuildTypeOptions(layer.rootLayerType);
            ModeOptions = BuildModeOptions();

            _suspendCommit = true;
            _isEnabled = layer.Enabled;
            _zIndex = layer.zindex;
            _layerTypeIndex = layer.layerTypeindex;
            _mode = layer.layerModes;
            _allowBleed = layer.allowBleed;
            _suspendCommit = false;

            LocService.Instance.PropertyChanged += OnLocaleVersionChanged;
        }

        private void OnLocaleVersionChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LocService.Version))
            {
                TypeOptions = BuildTypeOptions(_layer.rootLayerType);
                OnPropertyChanged(nameof(TypeOptions));
                OnPropertyChanged(nameof(LayerTypeIndex));
                ModeOptions = BuildModeOptions();
                OnPropertyChanged(nameof(ModeOptions));
                OnPropertyChanged(nameof(SelectedMode));
                OnPropertyChanged(nameof(BadgeText));
                OnPropertyChanged(nameof(HelpText));
            }
        }

        public Layer Model => _layer;

        private int _layerTypeIndex;
        public int LayerTypeIndex
        {
            get => _layerTypeIndex;
            set
            {
                // A ComboBox writes -1 when its list is replaced.
                if (value < 0 || !SetProperty(ref _layerTypeIndex, value)) return;
                OnPropertyChanged(nameof(HelpText));
                Commit(l => l.layerTypeindex = value);
            }
        }

        public LayerModeOption SelectedMode
        {
            get => ModeOptions.FirstOrDefault(o => o.Value == Mode);
            set { if (value != null) Mode = value.Value; }
        }

        private static IReadOnlyList<LayerModeOption> BuildModeOptions() =>
            [.. Enum.GetValues<LayerModes>().Select(m => new LayerModeOption(m, LocService.Instance[m.GetDisplayName()]))];

        public sealed record LayerModeOption(LayerModes Value, string Name);

        partial void OnIsEnabledChanged(bool value)
        {
            Commit(l => l.Enabled = value);
            _onLayerStateChanged?.Invoke();

            // EffectLayer is the per-device "all effects" toggle. Two side-
            // effects to fire here so the visual change is immediate AND
            // scoped strictly to this device:
            //   1. Mark every layer on this device with requestUpdate=true so
            //      the existing cleanup blocks in GameController.Update detach
            //      stale ledgroups on the next frame. Without this, effect-
            //      class groups sit frozen on their last brush evaluation and
            //      obscure the underlying base / dynamic painting.
            //   2. Tagged effects (startup, title) reconciled per-device -
            //      detach this device's group OR build a fresh one. Other
            //      devices' groups are untouched, so their animation phase
            //      isn't disturbed.
            if (_layer.rootLayerType == LayerType.EffectLayer)
            {
                MappingLayers.MarkDeviceLayersForUpdate(_layer.deviceGuid);
                Core.RGBController.SyncTaggedEffectsForDevice(_layer.deviceGuid);
            }
        }
        partial void OnZIndexChanged(int value)
        {
            Commit(l => l.zindex = value);
            // BadgeText derives from ZIndex for dynamic layers - nudge the
            // view so the card updates after a reorder.
            OnPropertyChanged(nameof(BadgeText));
        }
        partial void OnModeChanged(LayerModes value) => Commit(l => l.layerModes = value);
        partial void OnAllowBleedChanged(bool value) => Commit(l => l.allowBleed = value);

        private void Commit(Action<Layer> mutate)
        {
            if (_suspendCommit) return;
            mutate(_layer);
            _layer.requestUpdate = true;
            MappingLayers.UpdateLayer(_layer);
            MappingLayers.SaveSoon();
        }

        public string HelpText
        {
            get
            {
                if (_layer.rootLayerType == LayerType.EffectLayer)
                    return TextHelper.ParseLayerHelperText(
                        LocService.Instance["The effect layer displays effects over other layers, depending on which effects are enabled."]);
                var option = TypeOptions.ElementAtOrDefault(LayerTypeIndex);
                if (option == null || string.IsNullOrEmpty(option.Description)) return string.Empty;

                // For Job Gauge types, substitute a job-specific description when in-game.
                if (_layer.rootLayerType == LayerType.DynamicLayer &&
                    (option.Value == (int)DynamicLayerType.JobGaugeA ||
                     option.Value == (int)DynamicLayerType.JobGaugeB ||
                     option.Value == (int)DynamicLayerType.JobGaugeC))
                {
                    var job = GameController.GetCurrectJob();
                    if (GaugeHelp(job, (DynamicLayerType)option.Value) is { } jobDesc)
                        return TextHelper.ParseLayerHelperText($"{job}: {LocService.Instance[jobDesc]}");
                }

                return TextHelper.ParseLayerHelperText(option.Description);
            }
        }

        /// <summary>What a gauge layer shows for a job, or null when it has no text of its own. A first class shares the gauge of its job.</summary>
        internal static string GaugeHelp(Actor.Job job, DynamicLayerType gauge)
        {
            job = job switch
            {
                Actor.Job.PGL when gauge != DynamicLayerType.JobGaugeC => Actor.Job.MNK,
                Actor.Job.THM => Actor.Job.BLM,
                Actor.Job.ACN => Actor.Job.SMN,
                _ => job,
            };
            return _jobGaugeDescriptions.GetValueOrDefault((job, gauge));
        }

        // Job-specific gauge descriptions shown on the layer-type ComboBox header when
        // the game is attached. Falls through to the generic [LayerDisplay] Description
        // for any job or gauge slot that has no entry.
        private static readonly Dictionary<(Actor.Job, DynamicLayerType), string> _jobGaugeDescriptions = new()
        {
            // ── Job Gauge A ──────────────────────────────────────────────────────────
            { (Actor.Job.WAR, DynamicLayerType.JobGaugeA), "Beast Gauge (0–100). Fills via combo finishers; spend at 50+ with Fell Cleave or Decimate." },
            { (Actor.Job.PLD, DynamicLayerType.JobGaugeA), "Oath Gauge (0–100). Fills in combat; spend via Sheltron and Holy Sheltron." },
            { (Actor.Job.MNK, DynamicLayerType.JobGaugeA), "Chakra Stacks (0–5). Fill via Meditation hits; spend with The Forbidden Chakra." },
            { (Actor.Job.DRG, DynamicLayerType.JobGaugeA), "Life of the Dragon timer (0–20s). Starts when you use Geirskogul." },
            { (Actor.Job.BRD, DynamicLayerType.JobGaugeA), "Song Timer (0–45s). Tracks remaining duration of the active song; colour reflects which song is playing." },
            { (Actor.Job.WHM, DynamicLayerType.JobGaugeA), "Healing Lily timer (0–20s). Fills up until you get the next lily." },
            { (Actor.Job.BLM, DynamicLayerType.JobGaugeA), "Polyglot timer (0–30s), in the colour of Astral Fire, Umbral Ice or Paradox." },
            { (Actor.Job.SMN, DynamicLayerType.JobGaugeA), "Primal timer (0–30s), in the colour of Ifrit, Titan or Garuda." },
            { (Actor.Job.SCH, DynamicLayerType.JobGaugeA), "Fairy Gauge (0–100). Fills via Dissipation and Aetherflow spends; used by Fey Union (Aetherpact)." },
            { (Actor.Job.NIN, DynamicLayerType.JobGaugeA), "Kazematoi Stacks (0–5). Fill via Armor Crush; spend with Aeolian Edge." },
            { (Actor.Job.DRK, DynamicLayerType.JobGaugeA), "Blood Gauge (0–100). Fills via Souleater combos; spend at 50+ with Bloodspiller or Quietus." },
            { (Actor.Job.AST, DynamicLayerType.JobGaugeA), "Current Arcana. Colour matches the card currently being played." },
            { (Actor.Job.MCH, DynamicLayerType.JobGaugeA), "Heat Gauge (0–100). Fills with weaponskills; spend at 50+ with Hypercharge." },
            { (Actor.Job.SAM, DynamicLayerType.JobGaugeA), "Kenki Gauge (0–100). Fills via combos; spend with Hissatsu weaponskills." },
            { (Actor.Job.RDM, DynamicLayerType.JobGaugeA), "White Mana (0–100). Job Gauge B shows Black Mana." },
            { (Actor.Job.DNC, DynamicLayerType.JobGaugeA), "Fourfold Feathers (0–4). Spend with Fan Dance." },
            { (Actor.Job.GNB, DynamicLayerType.JobGaugeA), "Royal Guard. Lights every key while your tank stance is on." },
            { (Actor.Job.SGE, DynamicLayerType.JobGaugeA), "Addersgall timer (0–20s). Lights every key in the stack colour while you have all 3 stacks." },
            { (Actor.Job.RPR, DynamicLayerType.JobGaugeA), "Soul Gauge (0–100). Fills via combos and Soul Slice; spend at 50+ with Blood Stalk or Gluttony." },
            { (Actor.Job.VPR, DynamicLayerType.JobGaugeA), "Rattling Coil Stacks (0–3). Spend with Uncoiled Fury." },
            { (Actor.Job.PCT, DynamicLayerType.JobGaugeA), "Palette Gauge (0–100). Fills via Water in Blue; spend at 50+ with Subtractive Palette." },

            // ── Job Gauge B ──────────────────────────────────────────────────────────
            { (Actor.Job.WAR, DynamicLayerType.JobGaugeB), "Defiance. Lights every key in one colour while your tank stance is on, and in another while it is off." },
            { (Actor.Job.BRD, DynamicLayerType.JobGaugeB), "Soul Voice (0–100). Fills during songs; at 80+ Apex Arrow unlocks Blast Arrow." },
            { (Actor.Job.PLD, DynamicLayerType.JobGaugeB), "Confiteor Combo Timer. Tracks the remaining window to execute the Confiteor blade combo chain." },
            { (Actor.Job.MNK, DynamicLayerType.JobGaugeB), "Fury Stacks (0–4). Opo-opo, Raptor and Coeurl stacks added together." },
            { (Actor.Job.DRG, DynamicLayerType.JobGaugeB), "Firstminds' Focus (0–2). Spend both stacks with Wyrmwind Thrust." },
            { (Actor.Job.WHM, DynamicLayerType.JobGaugeB), "Healing Lilies (0–3), in the Blood Lily colour when Afflatus Misery is ready." },
            { (Actor.Job.BLM, DynamicLayerType.JobGaugeB), "Astral Soul Stacks (0–6). Fill with Fire IV during Astral Fire; spend all 6 stacks with Flare Star." },
            { (Actor.Job.SMN, DynamicLayerType.JobGaugeB), "Summon timer (0–15s), in the colour of Carbuncle, Dreadwyrm, Bahamut or Phoenix." },
            { (Actor.Job.SCH, DynamicLayerType.JobGaugeB), "Aetherflow Stacks (0–3). Spend with Energy Drain, Lustrate, Excogitation, Indomitability, or Sacred Soil." },
            { (Actor.Job.NIN, DynamicLayerType.JobGaugeB), "Ninki Gauge (0–100). Spend at 50+ with Bhavacakra or Bunshin." },
            { (Actor.Job.MCH, DynamicLayerType.JobGaugeB), "Battery Gauge (0–100). Spend at 50+ with Automaton Queen." },
            { (Actor.Job.DRK, DynamicLayerType.JobGaugeB), "Darkside timer (0–60s). Extended by Edge of Shadow and Flood of Shadow." },
            { (Actor.Job.AST, DynamicLayerType.JobGaugeB), "Drawn Card. Colour matches the next card currently held in hand." },
            { (Actor.Job.SAM, DynamicLayerType.JobGaugeB), "Meditation Stacks (0–3). Spend with Shoha." },
            { (Actor.Job.RDM, DynamicLayerType.JobGaugeB), "Black Mana (0–100). Job Gauge A shows White Mana." },
            { (Actor.Job.GNB, DynamicLayerType.JobGaugeB), "Cartridges (0–3). Spend with Gnashing Fang, Burst Strike or Fated Circle." },
            { (Actor.Job.DNC, DynamicLayerType.JobGaugeB), "Esprit Gauge (0–100). Fills when you and your partner attack; spend at 50+ with Saber Dance." },
            { (Actor.Job.RPR, DynamicLayerType.JobGaugeB), "Shroud Gauge (0–100). Spend at 50+ with Enshroud." },
            { (Actor.Job.SGE, DynamicLayerType.JobGaugeB), "Addersting Stacks (0–3). Spend with Toxikon." },
            { (Actor.Job.VPR, DynamicLayerType.JobGaugeB), "Serpent Offering (0–100). Spend at 50+ with Reawaken." },
            { (Actor.Job.PCT, DynamicLayerType.JobGaugeB), "Painted canvas. Lights every key in the colour of the motif you painted." },

            // ── Job Gauge C ──────────────────────────────────────────────────────────
            { (Actor.Job.DRG, DynamicLayerType.JobGaugeC), "Firstminds' Focus (0–2). Spend both stacks with Wyrmwind Thrust." },
            { (Actor.Job.DRK, DynamicLayerType.JobGaugeC), "Living Shadow Timer. Tracks the remaining duration of the Living Shadow summon." },
            { (Actor.Job.GNB, DynamicLayerType.JobGaugeC), "Combo Step (0–2). Shows progress through the Gnashing Fang and Reign of Beasts combos." },
            { (Actor.Job.MNK, DynamicLayerType.JobGaugeC), "Nadi (Lunar / Solar). Tracks which Nadi are accumulated; both are needed for Phantom Rush." },
            { (Actor.Job.PLD, DynamicLayerType.JobGaugeC), "Confiteor Combo Step (0–3). Shows progress through Confiteor → Blade of Faith → Truth → Valor." },
            { (Actor.Job.RDM, DynamicLayerType.JobGaugeC), "Mana Stacks (0–3). Fill via Enchanted Riposte → Zwerchhau → Redoublement; spend 3 with Verholy or Verflare." },
            { (Actor.Job.SAM, DynamicLayerType.JobGaugeC), "Kaeshi Ready. Lights every key while you can use Tsubame-gaeshi." },
            { (Actor.Job.VPR, DynamicLayerType.JobGaugeC), "Reawakened Timer. Also lights every key while a Serpent's Tail follow-up is ready." },
            { (Actor.Job.AST, DynamicLayerType.JobGaugeC), "Draw Type (Astral / Umbral). Lights while you hold cards, in the colour of the draw they came from." },

            // ── Beastmaster ──────────────────────────────────────────────────────────
            // BST had no gauge until game patch 7.57, which is why these slots used
            // to say the job had none.
            { (Actor.Job.BST, DynamicLayerType.JobGaugeA), "Tactical Points (0–100). Your own TP pool, spent on Beastmaster abilities." },
            { (Actor.Job.BST, DynamicLayerType.JobGaugeB), "Pet Tactical Points (0–100). The active pet's own pool, spent by its abilities rather than yours." },
            { (Actor.Job.BST, DynamicLayerType.JobGaugeC), "Natural Instinct (0–3). Stacks built by the Instinctual combo." },

            // ── Limited jobs ─────────────────────────────────────────────────────────
            // Blue Mage still has no job gauge, so the game gives us nothing to read.
            // Without an entry these fall through to the generic description, which
            // reads as though a gauge is coming and then never lights anything.
            { (Actor.Job.BLU, DynamicLayerType.JobGaugeA), "Blue Mage has no job gauge, so this layer stays dark. Pick another layer type for this job." },
            { (Actor.Job.BLU, DynamicLayerType.JobGaugeB), "Blue Mage has no job gauge, so this layer stays dark. Pick another layer type for this job." },
            { (Actor.Job.BLU, DynamicLayerType.JobGaugeC), "Blue Mage has no job gauge, so this layer stays dark. Pick another layer type for this job." },
        };

        public void Dispose()
        {
            LocService.Instance.PropertyChanged -= OnLocaleVersionChanged;
        }

        public void RefreshHelpText() => OnPropertyChanged(nameof(HelpText));

        [RelayCommand] private void Edit() => _onEdit?.Invoke(_layer.layerID);
        [RelayCommand] private void Copy() => _onCopy?.Invoke(_layer.layerID);
        [RelayCommand] private void Delete() => _onDelete?.Invoke(_layer.layerID);
        [RelayCommand] private void ClearKeys() => _onClearKeys?.Invoke();
        [RelayCommand] private void ReverseKeys() => _onReverseKeys?.Invoke();
        [RelayCommand] private void UndoKeys() => _onUndoKeys?.Invoke();

        private static readonly DynamicLayerType[] _dynamicLayerOrder =
        [
            DynamicLayerType.None,
            DynamicLayerType.Highlight,
            DynamicLayerType.Keybinds,
            DynamicLayerType.EnmityTracker,
            DynamicLayerType.TargetHP,
            DynamicLayerType.TargetCastbar,
            DynamicLayerType.HPTracker,
            DynamicLayerType.MPTracker,
            DynamicLayerType.JobGaugeA,
            DynamicLayerType.JobGaugeB,
            DynamicLayerType.JobGaugeC,
            DynamicLayerType.ExperienceTracker,
            DynamicLayerType.BattleStance,
            DynamicLayerType.Castbar,
            DynamicLayerType.JobClassesHighlight,
            DynamicLayerType.ReactiveWeatherHighlight,
            DynamicLayerType.FocusTargetHP,
            DynamicLayerType.FocusTargetCastbar,
            DynamicLayerType.Black,
        ];

        // The single source of the position-to-type mapping. Anything that
        // needs to translate a persisted layerTypeindex must read THIS list;
        // a private copy drifts the first time a layer type is added.
        internal static IReadOnlyList<DynamicLayerType> DynamicLayerOrder => _dynamicLayerOrder;

        /// <summary>The translated name of the type a saved layer has.</summary>
        internal static string TypeName(Layer layer) =>
            BuildTypeOptions(layer.rootLayerType).ElementAtOrDefault(layer.layerTypeindex)?.Name ?? LocService.Instance["None"];

        private static IReadOnlyList<LayerTypeOption> BuildTypeOptions(LayerType layerType) => layerType switch
        {
            LayerType.BaseLayer    => BuildOptionsFor<BaseLayerType>(),
            LayerType.DynamicLayer => BuildOptionsFor(_dynamicLayerOrder),
            LayerType.EffectLayer  => BuildOptionsFor<EffectLayerType>(),
            _ => Array.Empty<LayerTypeOption>()
        };

        private static IReadOnlyList<LayerTypeOption> BuildOptionsFor<TEnum>(IEnumerable<TEnum> values) where TEnum : struct, Enum
        {
            return values.Select(v =>
                {
                    var display = EnumExtensions.GetAttribute<LayerDisplay>((Enum)(object)v);
                    var rawName = display?.Name ?? v.ToString();
                    var rawDesc = display?.Description ?? string.Empty;
                    return new LayerTypeOption(
                        LocService.Instance[rawName],
                        Convert.ToInt32(v),
                        string.IsNullOrEmpty(rawDesc) ? rawDesc : LocService.Instance[rawDesc]);
                })
                .ToList();
        }

        private static IReadOnlyList<LayerTypeOption> BuildOptionsFor<TEnum>() where TEnum : struct, Enum
            => BuildOptionsFor(Enum.GetValues<TEnum>());
    }
}
