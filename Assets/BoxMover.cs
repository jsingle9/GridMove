using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using System.Linq;

public class BoxMover : MonoBehaviour, ICombatant, IEquipmentUser
{
    [SerializeField] GridController grid;
    public UnitMover mover;
    List<Ability> abilities = new List<Ability>();
    TargetingSystem targeting;
    IntentExecutor intentExecutor;
    // To telegraph fireball for now
    //[SerializeField] TelegraphStyle fireballTelegraphStyle;
    IntentResolver resolver;
    MoveIntent currentMoveIntent; // Only for exploration movement
    [SerializeField] int maxHP = 45;
    int currentHP;
    public int Initiative { get; set; }
    public bool HasMove { get; set; }
    public bool HasAction { get; set; }
    public bool HasBonusAction { get; set; }
    private int _remainingMovement;
    public int RemainingMovement
    {
        get => _remainingMovement;
        set
        {
            if (_remainingMovement != value)
            {
                Debug.Log($"[RemainingMovement] Changed from {_remainingMovement} to {value}. Stack: {UnityEngine.StackTraceUtility.ExtractStackTrace()}");
            }
            _remainingMovement = value;
        }
    }
    public bool turnStarted = false;
    public int armorClass;

    [SerializeField] int attackBonus = 5;
    [SerializeField] string baseDamageDice = "1d8";      // Base damage without weapon
    [SerializeField] private int baseDamageModifier = 3;         // Base modifier without weapon
    [SerializeField] int speed = 6;
    private ClassDef classDef;
    private ArmorDef armorDef;
    public string Name => name;

    // Stats getter /setters
    public int Speed
    {
        get => speed;
        set => speed = value;
    }

    //  Getter / Setter for AC
    public int ArmorClass
    {
        get => armorClass;
        set => armorClass = value;
    }

    public int AttackBonus => attackBonus;
    [SerializeField] private CharacterSheet characterSheet = new CharacterSheet();
    public CharacterSheet Sheet => characterSheet;
    public bool SecondWindUsedThisCombat { get; set; }
    public bool ActionSurgeUsedThisCombat { get; set; }
    [SerializeField] private FighterLoadout startingLoadout;
    [SerializeField] private MysticLoadout mysticLoadout;
    [SerializeField] private MageLoadout mageLoadout;
    [SerializeField] private SpellSlots spellSlots = new SpellSlots();
    [SerializeField] private SpellDefinition arcingBoltSpell;
    [SerializeField] private SpellDefinition breathOfLifeSpell;
    [SerializeField] private SpellDefinition cureWoundsSpell;
    [SerializeField] private SpellDefinition burningHandsSpell;
    [SerializeField] private SpellDefinition magicMissleSpell;
    [SerializeField] private SpellDefinition shatterSpell;
    [SerializeField] private SpellDefinition fireBoltSpell;
    [SerializeField] private SpellDefinition vineGraspSpell;
    [SerializeField] private SpellDefinition longstriderSpell;
    [SerializeField] private SpellTelegrapher spellTelegrapher;
    public SpellSlots Spellcasting => spellSlots;
    private StatusManager statusManager;

    private readonly List<Item> _inventory = new();
    private readonly Dictionary<EquipmentSlot, Item> _equippedItems = new();

    private ArmorItem equippedArmorItem;
    private ShieldItem equippedShieldItem;

    [SerializeField] private Sprite fighterSprite;
    [SerializeField] private Sprite mysticSprite;
    [SerializeField] private Sprite mageSprite;
    [SerializeField] private WeaponItem equippedWeapon;
    // Make UnitMover accessible to PartyMovementManager
    //public UnitMover mover => GetComponent<UnitMover>();

    public WeaponItem EquippedWeapon
    {
        get => equippedWeapon;
        private set => equippedWeapon = value;
    }

    public string DamageDice =>
        EquippedWeapon != null
            ? EquippedWeapon.damageDice
            : baseDamageDice;

    public int DamageModifier =>
        EquippedWeapon != null
            ? EquippedWeapon.damageBonus
            : baseDamageModifier;

    public int BaseDamageModifier
    {
            get => baseDamageModifier;
            set => baseDamageModifier = value;
    }

    public int GetBaseDamageModifier(){
        return baseDamageModifier;
    }

    //spell list and spell helpers
    private List<SpellAbility> spells = new List<SpellAbility>();



    void Awake()
    {
        // first first check if party manager already  created sheets
        if (characterSheet != null)
        {
            Debug.Log($"[BoxMover.Awake] Sheet already set by PartyManager, skipping load");
            return;
        }

        // FIRST: Try to load from GameStateManager
        if (GameStateManager.Instance != null)
        {
            CharacterSheet selectedSheet = GameStateManager.Instance.GetPlayerCharacter();
            if (selectedSheet != null)
            {
                Debug.Log($"[BoxMover.Awake] Loading saved character: {selectedSheet.ClassId}");
                characterSheet = selectedSheet;
            }
        }

        // THEN: Use loaded sheet (or default if nothing loaded)
        if (characterSheet == null)
            characterSheet = new CharacterSheet();

        if (characterSheet.Level < 1)
            characterSheet.Level = 1;

        // [REST OF YOUR EXISTING AWAKE CODE HERE - unchanged]
        CharacterClassType classType = ClassIdToClassType(characterSheet.ClassId);
        var rules = ClassRulesFactory.Create(classType);
        rules?.ApplyLevel1(characterSheet);
        rules?.ApplyLevelUp(characterSheet, 2);

        classDef = RulesLookups.GetClassDef(characterSheet.ClassId);
        armorDef = RulesLookups.GetArmorDefOrNull(equippedArmorItem);

        maxHP = RulesService.CalculateMaxHP(characterSheet, classDef);
        armorClass = RulesService.CalculateAC(characterSheet, armorDef);
        speed = RulesService.CalculateSpeed(characterSheet);

        if (characterSheet.CurrentHP <= 0)
            characterSheet.CurrentHP = maxHP;

        currentHP = Mathf.Clamp(characterSheet.CurrentHP, 0, maxHP);

        characterSheet.MaxHP = maxHP;
        characterSheet.ArmorClass = armorClass;
        characterSheet.Speed = speed;

        if (startingLoadout != null)
        {
            FighterLoadoutApplier.ApplyTo(this, startingLoadout);
            RefreshDerivedCombatStats();
        }

        RebuildAbilities();

        Debug.Log("Player abilities: " + abilities.Count);
        statusManager = new StatusManager(this);
    }

    private static CharacterClassType ClassIdToClassType(string classId)
    {
        switch (classId)
        {
            case "mystic":  return CharacterClassType.Mystic;
            case "fighter": return CharacterClassType.Fighter;
            case "mage":    return CharacterClassType.Mage;
            default:        return CharacterClassType.Fighter;
        }
    }

    void Start()
    {
        // Character data already loaded in Awake, just set up infrastructure
        if(grid == null)
        {
            grid = FindFirstObjectByType<GridController>();
        }

        if(grid == null)
        {
            Debug.LogError("BoxMover has no GridController!", this);
            return;
        }

        GridRegistry.Set(grid);
        targeting = new TargetingSystem(grid);
        mover = GetComponent<UnitMover>();
        mover.Initialize(grid);
        resolver = new IntentResolver(grid);
        intentExecutor = new IntentExecutor();
        intentExecutor.Initialize(grid, mover);

        Debug.Log($"[BoxMover.Start] Character ready: {characterSheet.ClassId}, HP={currentHP}/{maxHP}");
    }

    void Update()
    {
        mover.Tick();

        if(UnityEngine.InputSystem.Keyboard.current.fKey.wasPressedThisFrame)
        {
            Debug.Log("F key detected in BoxMover!");
            //InteractionSystem.Instance?.AttemptInteraction();
        }

        // Check if a queued ability is ready to execute after movement
        intentExecutor.CheckPendingAbilityExecution();

        CheckForProximityCombat();

        // Telegraph preview for targeted spells
        // Telegraph preview for targeted spells
        if(AbilityUI.Instance.CurrentPhase == PlayerTurnPhase.WaitingForTarget)
        {
            Vector3 mouseWorld = GetMouseWorld();
            Vector3Int gridPos = grid.WorldToGrid(mouseWorld);

            SpellAbility spell = AbilityUI.Instance.selectedSpell;
            Debug.Log($"[Telegraph] CurrentPhase=WaitingForTarget, spell={spell?.definition?.displayName ?? "NULL"}, telegraphStyle={spell?.definition?.telegraphStyle}");

            if (spell != null)
            {
                List<Vector3Int> affectedCells = new();

                Debug.Log($"[Telegraph] spell.definition.areaShape={spell.definition.areaShape}, spell.radius={spell.radius}");

                // Check if cone spell
                if (spell.definition.areaShape == SpellAreaShape.Cone)
                {
                    affectedCells = targeting.GetCellsInCone(grid.WorldToGrid(this.GetWorldPosition()), gridPos, spell.definition);
                    Debug.Log($"[Cone Telegraph] Affected cells: {affectedCells.Count}");
                }
                // Otherwise radius
                else if (spell.radius > 0)
                {
                    List<GridNode> affectedNodes = grid.GetNodesInRadius(gridPos, spell.radius);
                    foreach (var node in affectedNodes)
                    affectedCells.Add(node.gridPos);
                    Debug.Log($"[Radius Telegraph] Affected cells: {affectedCells.Count}");
                }
                else
                {
                    Debug.LogWarning($"[Telegraph] Spell has no area shape (not cone) and radius={spell.radius}");
                }

                if (affectedCells.Count > 0){
                    Debug.Log($"[Telegraph] Calling Show() with {affectedCells.Count} cells, telegraphStyle={spell.definition.telegraphStyle}");
                    spellTelegrapher.Show(grid, affectedCells, spell.definition.telegraphStyle);
                }
                else
                {
                    Debug.LogWarning($"[Telegraph] No affected cells to show!");
                }
            }
            else
            {
                Debug.LogWarning($"[Telegraph] selectedSpell is NULL!");
            }
        }

        else
        {
            // Clear telegraph when NOT targeting
            spellTelegrapher.Clear();
        }

        if(GameStateManager.Instance.CurrentGameState == GameState.Combat)
        {
            if(CombatManager.Instance.IsPlayersTurn(this))
            {
                if(UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    if(mover.IsMoving)
                    {
                        Debug.Log("Cannot end turn while moving");
                        return;
                    }

                    Debug.Log("Manual end turn");
                    FinishTurn();
                }
            }
        }
    }

    public void HandleLeftClick()
    {
        Debug.Log("HandleLeftClick - State: " + GameStateManager.Instance.CurrentGameState);
        if(EventSystem.current.IsPointerOverGameObject())
            return;
        // EXPLORE MODE
        if(GameStateManager.Instance.CurrentGameState == GameState.FreeExplore)
        {
            HandleExploreClick();
            return;
        }

        // COMBAT MODE
        if(GameStateManager.Instance.CurrentGameState == GameState.Combat)
        {
            HandleCombatClickRouter();
        }
    }

    void HandleExploreClick()
    {
        if(mover.IsMoving)
            return;

        // Don't allow clicks while party is moving
        if (PartyMovementManager.Instance != null && PartyMovementManager.Instance.IsPartyMoving)
            return;

        Vector3 worldClick = GetMouseWorld();
        Vector3Int gridPos = grid.WorldToGrid(worldClick);

        if(!grid.IsWalkable(gridPos))
            return;

        // Check if we should move the whole party or just this character
        // If this is the active member and there are other party members, move entire party
        if (IsActivePartyLeader())
        {
            PartyMovementManager.Instance?.MovePartyToCell(gridPos);
        }
        else
        {
            // Individual character movement (not leader)
            currentMoveIntent = new MoveIntent(gridPos);
            ResolveMoveIntent();
        }
    }

    // Helper method to check if this is the active party leader
    private bool IsActivePartyLeader()
    {
        if (PartyManager.Instance == null)
            return false;

        return PartyManager.Instance.ActiveMember == this;
    }

    /// <summary>
    /// Handle pure movement intents (exploration mode only)
    /// </summary>
    void ResolveMoveIntent()
    {
        if(currentMoveIntent == null)
            return;

        GridNode startNode = grid.GetNodeFromWorld(transform.position);
        if(startNode == null)
            return;

        List<GridNode> path = resolver.Resolve(currentMoveIntent, startNode);

        if(path == null || path.Count == 0)
            return;

        int moveCost = MovementCostUtility.CalculatePathCost(grid, path);

        if (moveCost > RemainingMovement)
        {
                int allowed = RemainingMovement;

                if (allowed <= 0)
                {
                    if (GameStateManager.Instance.CurrentGameState != GameState.Combat ||
                        !CombatManager.Instance.IsPlayersTurn(this))
                    {
                        mover.StartPath(path);
                        return;
                    }

                    Debug.Log("No movement left");
                    return;
                }

                int spent;
                path = MovementCostUtility.TrimPathToBudget(grid, path, allowed, out spent);
                moveCost = spent;

                if (path == null || path.Count == 0)
                {
                    Debug.Log("No reachable movement within budget");
                    return;
                }
        }

        RemainingMovement -= moveCost;

        if(RemainingMovement < 0)
            RemainingMovement = 0;

        HasMove = RemainingMovement > 0;

        //Debug.Log($"Movement spent: {moveCost}, remaining: {RemainingMovement}");

        mover.StartPath(path);
        currentMoveIntent = null;
    }

    void CheckForProximityCombat()
    {
        if (GameStateManager.Instance.CurrentGameState != GameState.FreeExplore)
            return;

        if (mover.IsMoving)
            return;

        // 1) Trigger range: can start combat if an enemy is seen within this range.
        float triggerRadius = 12f;
        float triggerRadiusSqr = triggerRadius * triggerRadius;

        // 2) Join range: same-encounter enemies can join without LoS if this close.
        float joinRadius = 6f;
        float joinRadiusSqr = joinRadius * joinRadius;

        // Snap player first so LoS uses the same final position combat starts from.
        Vector3Int snappedCell = grid.WorldToGrid(transform.position);
        transform.position = grid.GridToWorld(snappedCell);
        Vector3Int playerCell = snappedCell;

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, triggerRadius);

        ICombatant self = GetComponent<ICombatant>();
        if (self == null)
            return;

        // Find one valid trigger enemy (alive + active + within trigger radius + LoS)
        Enemy triggerEnemy = null;
        ICombatant triggerCombatant = null;

        foreach (Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponent<Enemy>();
            if (enemy == null) continue;
            if (!enemy.gameObject.activeInHierarchy) continue;

            ICombatant enemyCombatant = enemy.GetComponent<ICombatant>();
            if (enemyCombatant == null) continue;
            if (enemyCombatant.IsDead()) continue;

            Vector3 delta = enemy.transform.position - transform.position;
            if (delta.sqrMagnitude > triggerRadiusSqr) continue;

            Vector3Int enemyCell = grid.WorldToGrid(enemy.transform.position);
            if (!grid.HasLineOfSight(playerCell, enemyCell)) continue;

            triggerEnemy = enemy;
            triggerCombatant = enemyCombatant;
            break;
        }

        // No valid trigger => no combat
        if (triggerEnemy == null || triggerCombatant == null)
            return;

        string encounterId = triggerEnemy.EncounterId;

        List<ICombatant> participants = new List<ICombatant>();

        // Add all living party members
        if (PartyManager.Instance != null)
        {
            foreach (var member in PartyManager.Instance.Members)
            {
                if (member != null && !member.IsDead())
                {
                    participants.Add(member as ICombatant);
                }
            }
        }
        else
        {
            // Fallback: just add self
            participants.Add(self);
        }

        Debug.Log($"Added {participants.Count} party members to combat");

        foreach (Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponent<Enemy>();
            if (enemy == null) continue;
            if (!enemy.gameObject.activeInHierarchy) continue;
            if (enemy.EncounterId != encounterId) continue;

            ICombatant enemyCombatant = enemy.GetComponent<ICombatant>();
            if (enemyCombatant == null) continue;
            if (enemyCombatant.IsDead()) continue;

            Vector3 delta = enemy.transform.position - transform.position;
            float sqrDist = delta.sqrMagnitude;
            if (sqrDist > triggerRadiusSqr) continue; // hard cap from overlap query

            Vector3Int enemyCell = grid.WorldToGrid(enemy.transform.position);
            bool hasLos = grid.HasLineOfSight(playerCell, enemyCell);

            // Include if close OR visible
            if (sqrDist > joinRadiusSqr && !hasLos)
                continue;

            if (!participants.Contains(enemyCombatant))
                participants.Add(enemyCombatant);
        }

        // Must have at least one enemy
        if (participants.Count <= 1)
            return;

        Debug.Log($"Proximity combat triggered. EncounterId={encounterId}, Participants={participants.Count}");

        mover.Stop();
        currentMoveIntent = null;

        GameStateManager.Instance.EnterCombat();

        // Cancel any ongoing party movement when combat triggers
        if (PartyMovementManager.Instance != null)
        {
            PartyMovementManager.Instance.StopPartyMovement();
            Debug.Log("[CheckForProximityCombat] Stopped PartyMovementManager");
        }

        foreach (var participant in participants)
        {
            if (participant is BoxMover boxMover)
            {
                boxMover.RemainingMovement = 0;
                boxMover.HasMove = false;
                //Debug.Log($"[CheckForProximityCombat] Reset {boxMover.Name} RemainingMovement to 0");
            }
        }

        // Reset per-combat feature usage
        SecondWindUsedThisCombat = false;
        ActionSurgeUsedThisCombat = false;

        CombatManager.Instance.StartCombat(participants);
    }

    void FinishTurn()
    {
        CombatManager.Instance.EndTurn();
    }

    public void StartTurn()
    {
        Debug.Log($"[StartTurn] {characterSheet.ClassId} - HasAction set to true");
        if(turnStarted) return;

        Debug.Log("Player turn started");
        turnStarted = true;
        RefreshDerivedCombatStats();

        HasMove = true;
        HasAction = true;
        HasBonusAction = true;
        RemainingMovement = Speed;
        Debug.Log($"[StartTurn] Set RemainingMovement={RemainingMovement}, Speed={Speed}, HasMove={HasMove}");

        // Tell CombatUIManager who the active player is =====
        if (CombatUIManager.Instance != null)
        {
            CombatUIManager.Instance.SetActivePlayer(this);
            Debug.Log($"[StartTurn] Set CombatUIManager.currentPlayer to {this.Name}");
        }

        Debug.Log($"[StartTurn] THIS BoxMover: {this.Name}");
        Debug.Log($"[StartTurn] CombatUIManager.currentPlayer: {CombatUIManager.Instance?.CurrentPlayer?.Name ?? "NULL"}");
        Debug.Log($"[StartTurn] Are they the same? {this == CombatUIManager.Instance?.CurrentPlayer}");

        AbilityUI.Instance.CurrentPhase = PlayerTurnPhase.WaitingForAction;

        Debug.Log(
            "Choose an ability. The equipped weapon determines " +
            "whether Attack is melee or ranged."
        );

        statusManager.ProcessTurnStart();
        CombatUIManager.Instance?.RefreshCombatUI();
    }

    public void EndTurn()
    {
        Debug.Log("Player turn ended");
        turnStarted = false;
        statusManager.ProcessTurnEnd();
    }

    Vector3 GetMouseWorld()
    {
        if(Camera.main == null)
            return Vector3.zero;

        Vector3 mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        mousePos.z = -Camera.main.transform.position.z;

        Vector3 world = Camera.main.ScreenToWorldPoint(mousePos);
        world.z = 0;

        return world;
    }

    Enemy GetClickedEnemy()
    {
        if(Camera.main == null)
            return null;

        Vector2 screenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        Vector3 worldPos = Camera.main.ScreenToWorldPoint(screenPos);

        Vector3Int clickedCell = grid.WorldToGrid(worldPos);

        ICombatant occupant = grid.GetOccupant(clickedCell);

        if(occupant == null)
        {
            Debug.Log("No occupant at this cell.");
            return null;
        }

        if(occupant is Enemy enemy)
        {
            Debug.Log("Grid selected enemy: " + enemy.name);
            return enemy;
        }

        Debug.Log("Occupant is not an enemy: " + occupant);
        return null;
    }

    void HandleCombatClickRouter()
    {
        if(!CombatManager.Instance.IsPlayersTurn(this))
            return;

        if(mover.IsMoving)
            return;

        var phase = AbilityUI.Instance.CurrentPhase;

        if(phase == PlayerTurnPhase.WaitingForTarget)
        {
            HandleAbilityTargetClick();
        }
        else
        {
            HandleCombatMovementClick();
        }
    }

    void HandleAbilityTargetClick()
    {
        Ability ability = AbilityUI.Instance.selectedAbility;
        SpellAbility spell = AbilityUI.Instance.selectedSpell;

        if (ability == null && spell == null)
        {
            Debug.Log("No ability or spell selected");
            return;
        }

        // Use spell if available, otherwise use ability
        Ability toExecute = spell ?? ability;

        Vector3 click = GetMouseWorld();

        TargetData target = targeting.ResolveTarget(
            toExecute,
            this,
            click
        );

        if (target == null)
        {
            spellTelegrapher.Clear();
            Debug.Log("Invalid target");
            return;
        }

        /*
         * IntentExecutor decides whether an AttackAbility should:
         *
         * - resolve immediately for an equipped ranged weapon, or
         * - move into melee range and retry after movement for a melee weapon.
         */
        AbilityResult result = intentExecutor.ExecuteAbilityWithMovement(
            this,
            toExecute,
            target
        );

        if (!result.Success &&
            !intentExecutor.IsExecutingAbilityWithMovement())
        {
            spellTelegrapher.Clear();
            Debug.Log($"Ability failed: {result.FailureReason}");
            return;
        }

        grid.ClearAllHighlights();

        /*
         * Clear targeting immediately after a successful request—even when
         * melee movement was queued. IntentExecutor holds its own pending
         * target/ability state and will resolve the attack after movement.
         */

         
        if (result.Success)
        {
            spellTelegrapher.Clear();
            AbilityUI.Instance.CurrentPhase =
                PlayerTurnPhase.WaitingForAction;

            AbilityUI.Instance.selectedAbility = null;
            AbilityUI.Instance.selectedSpell = null;
        }
    }

    private void ApplyLoadoutForClass(string classId)
    {
        switch (classId)
        {
            case "fighter":
                if (startingLoadout != null)
                {
                    FighterLoadoutApplier.ApplyTo(this, startingLoadout);
                    RefreshDerivedCombatStats();
                }
                break;

            case "mystic":
                if (mysticLoadout != null)
                {
                    // Assuming you have a MysticLoadoutApplier
                    MysticLoadoutApplier.ApplyTo(this, mysticLoadout);
                    RefreshDerivedCombatStats();
                }
                break;

            case "mage":
                if (mageLoadout != null)
                {
                    // Assuming you have a MageLoadoutApplier
                    MageLoadoutApplier.ApplyTo(this, mageLoadout);
                    RefreshDerivedCombatStats();
                }
                break;
        }
    }

    private void SetSpriteForClass(string classId)
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;

        switch (classId)
        {
            case "fighter":
                if (fighterSprite != null) sr.sprite = fighterSprite;
                break;
            case "mystic":
                if (mysticSprite != null) sr.sprite = mysticSprite;
                break;
            case "mage":
                if (mageSprite != null) sr.sprite = mageSprite;
                break;
        }

        Debug.Log($"[SetSpriteForClass] Set sprite for {classId}");
    }

    void HandleCombatMovementClick()
    {
        if(!HasMove)
        {
            Debug.Log("Move already used");
            return;
        }

        Vector3 worldClick = GetMouseWorld();
        Vector3Int gridPos = grid.WorldToGrid(worldClick);

        if(!grid.IsWalkable(gridPos))
            return;

        currentMoveIntent = new MoveIntent(gridPos);
        ResolveMoveIntent();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 4f);
    }

    public int CurrentHP => currentHP;

    public void TakeDamage(int amount)
    {
        currentHP -= amount;
        characterSheet.CurrentHP = Mathf.Max(0, currentHP);
        Debug.Log($"{name} took {amount} damage. HP: {currentHP}");

        if (DamagePopupManager.Instance != null)
        {
            DamagePopupManager.Instance.ShowDamage(amount, transform.position);
        }

        // Flash red on hit
        StartCoroutine(FlashRed());

        if(currentHP <= 0)
            Die();
    }

    public bool IsDead()
    {
        return currentHP <= 0;
    }

    int ICombatant.CalculateMoveCost(List<GridNode> path)
    {
        if(path == null || path.Count == 0)
            return 0;

        return MovementCostUtility.CalculatePathCost(grid, path);
    }

    public int PreviewMoveCost(Intent intent)
    {
        GridNode startNode = grid.GetNodeFromWorld(transform.position);
        if(startNode == null) return -1;

        List<GridNode> path = resolver.Resolve(intent, startNode);
        if(path == null || path.Count == 0) return -1;

        return MovementCostUtility.CalculatePathCost(grid, path);
    }

    public void AddStatus(StatusEffect status)
    {
        statusManager.AddStatus(status);
    }

    public void RemoveStatus(StatusEffect status)
    {
        statusManager.RemoveStatus(status);
    }

    void Die()
    {
        Debug.Log($"{name} died at position: {transform.position}");
        SaveLoadService.SetLastDeathPosition(transform.position);

        // Save character state before death reload
        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.SetPlayerCharacter(characterSheet);
            Debug.Log($"[BoxMover.Die] Saved character state: {characterSheet.ClassId}");
        }

        statusManager.Clear();
        CombatManager.Instance.NotifyDeath(this);
        gameObject.SetActive(false);
    }

    public List<Ability> GetAbilities()
    {
        return abilities;
    }

    public Ability GetAbility(int slot)
    {
        if(slot < 0 || slot >= abilities.Count)
            return null;

        return abilities[slot];
    }

    public Vector3 GetWorldPosition()
    {
        return transform.position;
    }

    public void ShowTargetingHighlights(Ability ability)
    {
        targeting.HighlightValidTargets(ability, this);
    }

    public void ClearTargetingHighlights()
    {
        targeting.ClearTargetHighlights();
    }

    public bool IsPlayerControlled()
    {
        return true;
    }

    public void Heal(int amount)
    {
        currentHP += amount;

        if(currentHP > maxHP)
            currentHP = maxHP;

        characterSheet.CurrentHP = currentHP;

        Debug.Log($"{this} healed to {currentHP}/{maxHP}");
    }

    private IEnumerator FlashRed()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if(sr != null)
        {
            Color originalColor = sr.color;
            sr.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            sr.color = originalColor;
        }
    }

    public virtual List<Vector3Int> GetOccupiedCells()
    {
        Vector3Int origin = grid.WorldToGrid(transform.position);

        return new List<Vector3Int>
        {
            origin
        };
    }

    public List<ICombatant> GetEnemiesInProximityWithLineOfSight(float combatRadius)
    {
        List<ICombatant> found = new List<ICombatant>();

        if(grid == null)
            return found;

        float combatRadiusSqr = combatRadius * combatRadius;
        Vector3Int playerCell = grid.WorldToGrid(transform.position);

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, combatRadius);

        foreach(Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponent<Enemy>();
            if(enemy == null)
                continue;

            Vector3 delta = enemy.transform.position - transform.position;
            if(delta.sqrMagnitude > combatRadiusSqr)
                continue;

            Vector3Int enemyCell = grid.WorldToGrid(enemy.transform.position);

            if(!grid.HasLineOfSight(playerCell, enemyCell))
                continue;

            ICombatant c = enemy.GetComponent<ICombatant>();
            if(c != null && !found.Contains(c))
                found.Add(c);
        }

        return found;
    }

    private void RefreshDerivedCombatStats()
    {
        classDef = RulesLookups.GetClassDef(characterSheet.ClassId);
        armorDef = RulesLookups.GetArmorDefOrNull(equippedArmorItem);

        maxHP = RulesService.CalculateMaxHP(characterSheet, classDef);

        int dexMod = GetAbilityModifier(characterSheet.Scores.DEX);
        int shieldBonus = equippedShieldItem != null ? equippedShieldItem.acBonus : 0;
        armorClass = ArmorCalculator.CalculateAC(equippedArmorItem, dexMod, shieldBonus);

        speed = RulesService.CalculateSpeed(characterSheet);
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);

        characterSheet.MaxHP = maxHP;
        characterSheet.ArmorClass = armorClass;
        characterSheet.Speed = speed;
        characterSheet.HasShieldEquipped = equippedShieldItem != null;
        characterSheet.EquippedArmorId = equippedArmorItem != null ? equippedArmorItem.armorId : "";
        characterSheet.EquippedWeaponId = equippedWeapon != null ? equippedWeapon.itemId : "";
    }

    public void SetCharacterSheet(CharacterSheet loadedSheet)
    {
        if (loadedSheet == null) return;

        characterSheet = loadedSheet;
        Debug.Log($"SetCharacterSheet called. Incoming HP={characterSheet.CurrentHP}");

        // Apply class rules to populate features and stats
        CharacterClassType classType = ClassIdToClassType(characterSheet.ClassId);
        var rules = ClassRulesFactory.Create(classType);
        rules?.ApplyLevel1(characterSheet);
        rules?.ApplyLevelUp(characterSheet, 2);

        ApplyLoadoutForClass(characterSheet.ClassId);
        SetSpriteForClass(characterSheet.ClassId);

        RebuildAbilities();
        RefreshDerivedCombatStats();

        currentHP = Mathf.Clamp(characterSheet.CurrentHP, 0, maxHP);
        characterSheet.CurrentHP = currentHP;

        Debug.Log($"After SetCharacterSheet: SheetHP={characterSheet.CurrentHP}, CurrentHP={CurrentHP}, MaxHP={maxHP}");

        statusManager = new StatusManager(this);
    }

    // this method is just for playtesting / debugging purposes
    // remove from production code
    public void ReviveFromLoad(bool resetCombatResources = true)
    {
        // 1) Ensure actor is active
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        // 2) Recompute derived stats from loaded sheet
        RefreshDerivedCombatStats();

        // 3) Ensure runtime HP is valid/alive
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);
        if (currentHP <= 0)
            currentHP = Mathf.Max(1, maxHP); // full heal fallback for death-load

        characterSheet.CurrentHP = currentHP;

        // 4) Clear transient statuses/effects
        statusManager?.Clear();

        // 5) Normalize turn state
        turnStarted = false;
        HasMove = false;
        HasAction = false;
        HasBonusAction = false;
        RemainingMovement = 0;

        // 6) Reset per-combat feature usage (optional but recommended for death-load)
        if (resetCombatResources)
        {
            SecondWindUsedThisCombat = false;
            ActionSurgeUsedThisCombat = false;
        }

        Debug.Log($"ReviveFromLoad: active={gameObject.activeSelf}, HP={currentHP}/{maxHP}, SWUsed={SecondWindUsedThisCombat}, ASUsed={ActionSurgeUsedThisCombat}");
    }

    ////////////////////////////////////////////////////////////
    // inventory and equipment methods
    ///////////////////////////////////////////////////////////
    public void AddItem(Item item)
    {
        if (item == null || _inventory.Contains(item))
            return;

        _inventory.Add(item);
        SyncInventoryToSheet();
    }

    public void EquipWeapon(WeaponItem weapon)
    {
        if (weapon == null)
            return;

        TryEquip(weapon);

        Debug.Log(
            $"Equipped weapon: {weapon.itemName} | " +
            $"type={weapon.weaponType} | " +
            $"range={weapon.range} | " +
            $"damage={weapon.damageDice} | " +
            $"bonus={weapon.damageBonus}"
        );
    }

    public void EquipArmor(ArmorItem armor)
    {
        if (armor == null)
            return;

        TryEquip(armor);
        Debug.Log($"Equipped armor asset: {armor.itemName}, AC now {ArmorClass}");
    }

    public void EquipShield(ShieldItem shield)
    {
        if (shield == null)
            return;

        TryEquip(shield);
        Debug.Log($"Equipped shield asset: {shield.itemName}, AC now {ArmorClass}");
    }

    public IReadOnlyList<Item> GetInventoryItems()
    {
        return _inventory;
    }

    public void RemoveItem(Item item)
    {
        if (item == null)
            return;

        _inventory.Remove(item);
        SyncInventoryToSheet();
    }

    public Item GetEquippedItem(EquipmentSlot slot)
    {
        _equippedItems.TryGetValue(slot, out Item item);
        return item;
    }

    public bool TryEquip(Item item)
    {
        if (item == null || !item.CanEquip || !item.EquipSlot.HasValue)
            return false;

        EquipmentSlot slot = item.EquipSlot.Value;

        if (!_inventory.Contains(item))
            _inventory.Add(item);

        _equippedItems[slot] = item;

        switch (item)
        {
            case WeaponItem weapon:
                equippedWeapon = weapon;
                break;

            case ArmorItem armor:
                equippedArmorItem = armor;
                armorDef = RulesLookups.GetArmorDefOrNull(armor);
                break;

            case ShieldItem shield:
                equippedShieldItem = shield;
                break;
        }

        RefreshDerivedCombatStats();
        SyncEquipmentToSheet();
        SyncInventoryToSheet();

        return true;
    }

    public bool TryUnequip(EquipmentSlot slot)
    {
        if (!_equippedItems.TryGetValue(slot, out Item equipped))
            return false;

        _equippedItems.Remove(slot);

        switch (slot)
        {
            case EquipmentSlot.Weapon:
                equippedWeapon = null;
                break;

            case EquipmentSlot.Torso:
                equippedArmorItem = null;
                armorDef = null;
                break;

            case EquipmentSlot.Shield:
                equippedShieldItem = null;
                break;
        }

        RefreshDerivedCombatStats();
        SyncEquipmentToSheet();
        SyncInventoryToSheet();

        return true;
    }

    private void SyncInventoryToSheet()
    {
        characterSheet.InventoryItemIds = _inventory
            .Where(i => i != null && !string.IsNullOrWhiteSpace(i.itemId))
            .Select(i => i.itemId)
            .Distinct()
            .ToList();
    }

    private void SyncEquipmentToSheet()
    {
        characterSheet.EquippedItems = _equippedItems
            .Where(kvp => kvp.Value != null && !string.IsNullOrWhiteSpace(kvp.Value.itemId))
            .Select(kvp => new EquippedItemRecord
            {
                Slot = kvp.Key,
                ItemId = kvp.Value.itemId
            })
            .ToList();

        characterSheet.EquippedWeaponId = equippedWeapon != null ? equippedWeapon.itemId : "";
        characterSheet.EquippedArmorId = equippedArmorItem != null ? equippedArmorItem.armorId : "";
        characterSheet.HasShieldEquipped = equippedShieldItem != null;
    }

    /// ability methods
    private static int GetAbilityModifier(int score)
    {
        return Mathf.FloorToInt((score - 10) / 2f);
    }

    public bool TryForceMoveToCell(Vector3Int destinationCell)
    {
        if (grid == null)
        {
            Debug.LogError("TryForceMoveToCell failed: grid is null.", this);
            return false;
        }

        Vector3Int currentCell = grid.WorldToGrid(GetWorldPosition());

        if (!grid.TryRelocateCombatant(this, destinationCell))
            return false;

        Debug.Log($"{Name} forced move: {currentCell} -> {destinationCell}");
        return true;
    }

    private void RebuildAbilities()
    {
        abilities.Clear();
        spells.Clear();

        // Abilities every player always has.
        abilities.Add(new AttackAbility());           // Slot 0

        if (characterSheet == null)
        {
            Debug.LogWarning("BoxMover: Cannot add class abilities because CharacterSheet is null.");
            return;
        }

        characterSheet.FeatureIds ??= new List<string>();

        // Fighter abilities.


        if (characterSheet.ClassId == "fighter"){

            if (characterSheet.FeatureIds.Contains(FeatureIds.SecondWind))
                abilities.Add(new SecondWindAbility(new DefaultSecondWindConfig()));

            if (characterSheet.FeatureIds.Contains(FeatureIds.ActionSurge))
                abilities.Add(new ActionSurgeAbility(new DefaultActionSurgeConfig()));

            abilities.Add(new ShieldSlamAbility());
        }

        // Mystic abilities.
        if (characterSheet.FeatureIds.Contains(FeatureIds.PsionicFocus))
            abilities.Add(new PsionicFocusAbility());

        if (characterSheet.FeatureIds.Contains(FeatureIds.MindThrustI))
            abilities.Add(new MindThrustAbility());  // STAYS IN ABILITIES

        //if (characterSheet.FeatureIds.Contains(FeatureIds.PsionicStrike))
          //  abilities.Add(new PsionicStrikeAbility());  // STAYS IN ABILITIES

        // Mystic & Mage get Cast Spell button
        if (characterSheet.ClassId == "mystic" || characterSheet.ClassId == "mage")
            abilities.Add(new CastSpellAbility());
   // Slot 4 (button 5)

        // ADD SPELLS TO SPELLS LIST
        if (characterSheet.ClassId == "mystic")
        {

            if (arcingBoltSpell != null)
                spells.Add(new SpellAbility(arcingBoltSpell));
            if (breathOfLifeSpell != null)
                spells.Add(new SpellAbility(breathOfLifeSpell));
            if (cureWoundsSpell != null)
                spells.Add(new SpellAbility(cureWoundsSpell));
            // Add burningHands if you have it serialized
            if (burningHandsSpell != null)
                spells.Add(new SpellAbility(burningHandsSpell));
            if (vineGraspSpell != null)
                spells.Add(new SpellAbility(vineGraspSpell));
        }

        // mage specific abilities
        // ADD MAGE ABILITIES AND SPELL LIST
        if (characterSheet.ClassId == "mage")
        {
            if (characterSheet.FeatureIds.Contains(FeatureIds.ArcaneFortitude))
                abilities.Add(new ArcaneFortitudeAbility());

                //abilities.Add(new CastSpellAbility());
            // level 0 cantrips
            if (arcingBoltSpell != null)
                spells.Add(new SpellAbility(arcingBoltSpell));
            if (fireBoltSpell != null)
                spells.Add(new SpellAbility(fireBoltSpell));
            if (vineGraspSpell != null)
                spells.Add(new SpellAbility(vineGraspSpell));
//            if (longstriderSpell != null)
//                spells.Add(new SpellAbility(longstriderSpell));

            // level 1 spells
            if (magicMissleSpell != null)
                spells.Add(new SpellAbility(magicMissleSpell));
            if (shatterSpell != null)
                spells.Add(new SpellAbility(shatterSpell));
            if (longstriderSpell != null)
                spells.Add(new SpellAbility(longstriderSpell));
            // Add burningHands if you have it serialized
            if (burningHandsSpell != null)
                spells.Add(new SpellAbility(burningHandsSpell));
        }

        Debug.Log(
            $"BoxMover: rebuilt abilities for class={characterSheet.ClassId}; " +
            $"features=[{string.Join(", ", characterSheet.FeatureIds)}]; " +
            $"abilityCount={abilities.Count}; spellCount={spells.Count}"
        );
    }
    // spell helpers
    public List<SpellAbility> GetSpells()
    {
        return spells;
    }

    public int GetSpellCount()
    {
        return spells.Count;
    }

    public bool CanCastSpell(int spellLevel)
    {
        if (spellLevel == 0) return true;  // Cantrips
        return Spellcasting.GetAvailableSlots(spellLevel) > 0;
    }

    public bool TryCastSpell(int spellLevel)
    {
        if (spellLevel == 0) return true;  // Cantrips
        return Spellcasting.TrySpendSlot(spellLevel);
    }

    public int GetAbilityCount()
    {
        return abilities.Count;
    }
}
