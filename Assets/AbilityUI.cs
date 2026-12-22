using UnityEngine;
using UnityEngine.InputSystem;

public class AbilityUI : MonoBehaviour
{
    private GridController grid;
    private TargetingSystem targetingSystem;

    public static AbilityUI Instance;

    public PlayerTurnPhase CurrentPhase;
    public Ability selectedAbility;
    public BoxMover player;
    public SpellAbility selectedSpell;

    private AOEVisualizer aoeVisualizer;

    [SerializeField] private AbilityButtonUI[] abilityButtons;

    private void Awake()
    {
        Instance = this;

        grid = FindFirstObjectByType<GridController>();
        targetingSystem = new TargetingSystem(grid);

        CurrentPhase = PlayerTurnPhase.WaitingForAction;

        Debug.Log("AbilityUI Awake() fired");

        aoeVisualizer = GetComponent<AOEVisualizer>();

        if (aoeVisualizer == null)
        {
            GameObject aoeObject = new GameObject("AOEVisualizer");
            aoeObject.transform.SetParent(transform);
            aoeVisualizer = aoeObject.AddComponent<AOEVisualizer>();
        }
    }

    private void Start()
    {
        // Get the active player from PartyManager (exploration mode)
        if (player == null && PartyManager.Instance != null)
        {
            player = PartyManager.Instance.ActiveMember;
            Debug.Log($"[AbilityUI.Start] Set player from PartyManager: {player?.Name}");
        }

        RefreshAbilityButtons();
    }

    private void Update()
    {
        // Cancel targeting with Q.
        if (CurrentPhase == PlayerTurnPhase.WaitingForTarget &&
            Keyboard.current.qKey.wasPressedThisFrame)
        {
            CancelAbility();
            grid?.ClearAllHighlights();
            CurrentPhase = PlayerTurnPhase.WaitingForAction;
            return;
        }

        if (CurrentPhase != PlayerTurnPhase.WaitingForAction)
            return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            TryActivateAbilitySlot(0, "KEYBIND");
            return;
        }

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            TryActivateAbilitySlot(1, "KEYBIND");
            return;
        }

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
        {
            TryActivateAbilitySlot(2, "KEYBIND");
            return;
        }

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
        {
            TryActivateAbilitySlot(3, "KEYBIND");
            return;
        }

        if (Keyboard.current.digit5Key.wasPressedThisFrame)
        {
            Debug.Log("===== DIGIT 5 PRESSED =====");
            Debug.Log($"CurrentPhase: {CurrentPhase}");
            Debug.Log($"Player: {player}");
            if (player != null)
            {
                Debug.Log($"Player ability count: {player.GetAbilityCount()}");
                Ability ability = player.GetAbility(4);
                Debug.Log($"Ability at slot 4: {(ability != null ? ability.AbilityName : "NULL")}");
            }
            TryActivateAbilitySlot(4, "KEYBIND");
            return;
        }


    }

    public void SelectAbility(int slot)
    {
        if (player == null)
        {
            Debug.LogWarning("SelectAbility: player is null.");
            return;
        }

        selectedAbility = player.GetAbility(slot);

        if (selectedAbility == null)
        {
            Debug.Log($"No ability in slot {slot}");
            return;
        }

        Debug.Log($"Selected ability: {selectedAbility.AbilityName}");
    }

    public void CancelAbility()
    {
        aoeVisualizer?.HideAOE();

        selectedAbility = null;

        Debug.Log("Ability canceled");
    }

    public void BeginTargetingForSelectedAbility(string sourceTag)
    {
        // CRITICAL FIX: Sync player reference from PartyManager before proceeding
        if (player == null && PartyManager.Instance != null)
        {
            player = PartyManager.Instance.ActiveMember;
            Debug.LogWarning("[BeginTargetingForSelectedAbility] Player was null, synced from PartyManager");
        }

        if (selectedAbility == null || player == null || grid == null)
        {
            Debug.LogError($"[BeginTargetingForSelectedAbility] FAILED: ability={selectedAbility?.AbilityName ?? "NULL"}, player={player?.Name ?? "NULL"}, grid={grid}");
            return;
        }

        grid.ClearAllHighlights();
        Debug.Log("***+++BeginTargetingForSelectedAbility fired+++***");
        Debug.Log(
            $"[ABILITY ENTRY] source={sourceTag} " +
            $"abilityName={selectedAbility.AbilityName} " +
            $"abilityType={selectedAbility.GetType().Name} " +
            $"targetingMode={selectedAbility.targetingMode} " +
            $"user={player.Name}"
        );

        if (selectedAbility is AttackAbility attackAbility)
        {
            attackAbility.RefreshTargetingRange(player);
        }

        Debug.Log($"[BeginTargetingForSelectedAbility] About to highlight targets. " +
            $"selectedAbility={selectedAbility?.AbilityName} " +
            $"player={player?.Name} " +
            $"grid={grid}");

        targetingSystem.HighlightValidTargets(selectedAbility, player);

        Debug.Log("[BeginTargetingForSelectedAbility] HighlightValidTargets completed");
    }

    public void TryActivateAbilitySlot(int slot, string sourceTag)
    {
        // Sync player from PartyManager if null
        if (player == null && PartyManager.Instance != null)
        {
            player = PartyManager.Instance.ActiveMember;
            Debug.LogWarning("[TryActivateAbilitySlot] Player was null, synced from PartyManager");
        }

        // DON'T re-trigger if we're already targeting this ability
        if (CurrentPhase == PlayerTurnPhase.WaitingForTarget && selectedAbility != null)
        {
            Debug.Log("[TryActivateAbilitySlot] Already in targeting phase, ignoring duplicate call");
            return;
        }

        Debug.Log($"[TryActivateAbilitySlot] CALLED - slot={slot}, player={player?.Name ?? "NULL"}, selectedAbility={selectedAbility?.AbilityName ?? "NULL"}");

        if (player == null)
        {
            Debug.LogError("TryActivateAbilitySlot: player is null and PartyManager unavailable.");
            return;
        }

        Ability ability = player.GetAbility(slot);

        if (ability == null)
        {
            Debug.Log($"No ability in slot {slot}");
            return;
        }

        if (!ability.CanUse(player))
        {
            Debug.Log($"{ability.AbilityName} cannot be used right now.");
            return;
        }

        selectedAbility = ability;
        // Only clear highlights when ENTERING targeting phase, not repeatedly
        if (CurrentPhase != PlayerTurnPhase.WaitingForTarget)
        {
            grid?.ClearAllHighlights();
        }

        Debug.Log(
            $"[ABILITY ACTIVATE] source={sourceTag} " +
            $"slot={slot} " +
            $"ability={ability.AbilityName} " +
            $"mode={ability.targetingMode}"
        );

        bool selfCast =
            ability.targetingMode == TargetingMode.Self ||
            ability.Range <= 0f;

        Debug.Log($"[TryActivateAbilitySlot] selfCast={selfCast}");

        if (selfCast)
        {
            Debug.Log($"[TryActivateAbilitySlot] Self-casting {ability.AbilityName}");
            TargetData selfTarget = new TargetData
            {
                primaryTarget = player,
                user = player
            };

            selfTarget.unitsInArea.Add(player);

            AbilityResult result = ability.TryUse(
                player,
                selfTarget
            );

            if (!result.Success)
            {
                Debug.Log(
                    $"Ability failed: {result.FailureReason}"
                );
            }

            CurrentPhase = PlayerTurnPhase.WaitingForAction;
            selectedAbility = null;

            return;
        }

        Debug.Log($"[TryActivateAbilitySlot] NOT self-cast, entering targeting phase");
        CurrentPhase = PlayerTurnPhase.WaitingForTarget;

        BeginTargetingForSelectedAbility(sourceTag);
    }

    public void RefreshAbilityButtons()
    {
        if (player == null || abilityButtons == null)
        {
            Debug.LogWarning($"RefreshAbilityButtons early exit: player={player}, buttons={abilityButtons}");
            return;
        }

        Debug.Log($"[RefreshAbilityButtons] abilityButtons.Length={abilityButtons.Length}, player ability count={player.GetAbilityCount()}");

        for (int i = 0; i < abilityButtons.Length; i++)
        {
            Ability ability = player.GetAbility(i);

            Debug.Log($"  Slot {i}: ability={(ability != null ? ability.AbilityName : "NULL")} | Button active={abilityButtons[i].gameObject.activeSelf}");

            abilityButtons[i].gameObject.SetActive(
                ability != null
            );

            if (ability != null)
            {
                abilityButtons[i].SetAbility(ability, i);
            }
        }
    }

    private void OnEnable()
    {
        if (PartyManager.Instance != null)
        {
            PartyManager.Instance.OnPartyMemberChanged += OnActivePartyMemberChanged;
        }
    }

    private void OnDisable()
    {
        if (PartyManager.Instance != null)
        {
            PartyManager.Instance.OnPartyMemberChanged -= OnActivePartyMemberChanged;
        }
    }

    private void OnActivePartyMemberChanged(BoxMover newMember)
    {
        player = newMember;
        RefreshAbilityButtons();
        Debug.Log($"[AbilityUI] Party member changed to {newMember?.Name}");
    }
}
