using UnityEngine;
using System.Collections.Generic;

public class TargetingSystem
{
    GridController grid;
    List<TileVisual> highlightedVisuals = new List<TileVisual>();

    public TargetingSystem(GridController grid)
    {
        this.grid = grid;
    }

    public TargetData ResolveTarget(Ability ability, ICombatant user, Vector3 worldClick)
    {
        TargetData data = new TargetData();
        data.user = user;

        Vector3Int gridPos = grid.WorldToGrid(worldClick);
        data.preferredTargetCell = gridPos;
        data.tile = grid.GetNodeFromWorld(grid.GridToWorld(gridPos));

        Debug.Log($"[ResolveTarget] ===== START =====");
        Debug.Log($"[ResolveTarget] Ability: {ability?.AbilityName ?? "NULL"}");
        Debug.Log($"[ResolveTarget] Targeting mode: {ability?.targetingMode}");
        Debug.Log($"[ResolveTarget] Click at world {worldClick}, grid {gridPos}");

        // Heal special case (keep if you added it)
        if (ability is HealAbility)
        {
            ICombatant player = FindPlayerBoxCombatant();
            if (player != null && !player.IsDead())
            {
                data.primaryTarget = player;
                data.unitsInArea.Add(player);
                data.preferredTargetCell = grid.WorldToGrid(player.GetWorldPosition());
                if (ability.targetingMode == TargetingMode.Area && data.tile == null)
                    return null;
            }
            return data;
        }

        ICombatant occupant = grid.GetOccupant(gridPos);
        Debug.Log($"[ResolveTarget] GetOccupant at {gridPos}: {occupant?.Name ?? "NULL"}");

        // NEW: multi-tile fallback
        if (occupant == null)
        {
            Debug.Log($"[ResolveTarget] No occupant at clicked cell, checking multi-tile units...");
            List<ICombatant> valid = GetValidTargets(ability, user);
            Debug.Log($"[ResolveTarget] Valid targets count: {valid?.Count ?? 0}");

            foreach (var t in valid)
            {
                Debug.Log($"[ResolveTarget]   Checking {t.Name} occupied cells...");
                var occ = t.GetOccupiedCells();
                if (occ != null)
                {
                    Debug.Log($"[ResolveTarget]   {t.Name} occupies {occ.Count} cells: {string.Join(", ", occ)}");
                    if (occ.Contains(gridPos))
                    {
                        occupant = t;
                        Debug.Log($"[ResolveTarget]   FOUND! {t.Name} occupies clicked cell");
                        break;
                    }
                }
            }
        }

        Debug.Log($"[ResolveTarget] Final occupant: {occupant?.Name ?? "NULL"}");

        if (occupant != null)
        {
            Debug.Log($"[ResolveTarget] Occupant type: {occupant.GetType().Name}");
            Debug.Log($"[ResolveTarget] User type: {user.GetType().Name}");
            Debug.Log($"[ResolveTarget] Checking targeting mode: {ability.targetingMode}");

            switch (ability.targetingMode)
            {
                case TargetingMode.Self:
                    Debug.Log($"[ResolveTarget]   Mode: SELF - occupant == user? {occupant == user}");
                    if (occupant == user) data.primaryTarget = occupant;
                    break;
                case TargetingMode.Ally:
                    bool isAlly = IsAlly(user, occupant);
                    Debug.Log($"[ResolveTarget]   Mode: ALLY - IsAlly({user.Name}, {occupant.Name})? {isAlly}");
                    if (isAlly) data.primaryTarget = occupant;
                    break;
                case TargetingMode.AllyOrSelf:
                    bool isSelf = occupant == user;
                    bool isAlly2 = IsAlly(user, occupant);
                    Debug.Log($"[ResolveTarget]   Mode: ALLYORSELF - isSelf? {isSelf}, IsAlly? {isAlly2}");
                    if (isSelf || isAlly2) data.primaryTarget = occupant;
                    break;
                case TargetingMode.Enemy:
                    bool isEnemy = IsEnemy(user, occupant);
                    Debug.Log($"[ResolveTarget]   Mode: ENEMY - IsEnemy({user.Name}, {occupant.Name})? {isEnemy}");
                    if (isEnemy) data.primaryTarget = occupant;
                    break;
                case TargetingMode.Area:
                    Debug.Log($"[ResolveTarget]   Mode: AREA - setting as primaryTarget");
                    data.primaryTarget = occupant;
                    break;
            }
            Debug.Log($"[ResolveTarget] After switch, primaryTarget: {data.primaryTarget?.Name ?? "NULL"}");
        }

        // Handle cone spells
        SpellAbility spellAbility = ability as SpellAbility;
        if (spellAbility != null && spellAbility.definition.areaShape == SpellAreaShape.Cone)
        {
            Vector3Int userCell = grid.WorldToGrid(user.GetWorldPosition());
            List<Vector3Int> coneCells = GetCellsInCone(grid.WorldToGrid(user.GetWorldPosition()), gridPos, spellAbility.definition);
            Debug.Log($"[ResolveTarget] Cone cells: {coneCells.Count}");
            data.unitsInArea = new();

            foreach (var cell in coneCells)
            {
                if (cell == userCell)
                    continue;

                ICombatant unit = grid.GetOccupant(cell);
                Debug.Log($"[ResolveTarget] Adding enemy to area: {unit}");
                if (unit != null && IsEnemy(user, unit))
                    data.unitsInArea.Add(unit);
            }
            Debug.Log($"[ResolveTarget] Total enemies in area: {data.unitsInArea.Count}");
            if (data.unitsInArea.Count > 0)
                data.primaryTarget = data.unitsInArea[0];

            Debug.Log($"[ResolveTarget] Returning with primaryTarget: {data.primaryTarget?.Name ?? "NULL"}");
            return data;
        }

        // Handle radius spells
        if (ability.radius > 0)
            data.unitsInArea = GetUnitsInRadius(gridPos, ability.radius);
        else if (data.primaryTarget != null)
            data.unitsInArea.Add(data.primaryTarget);

        Debug.Log($"[ResolveTarget] ===== END ===== primaryTarget: {data.primaryTarget?.Name ?? "NULL"}");
        return data;
    }

    List<ICombatant> GetUnitsInRadius(Vector3Int center, int radius)
    {
        List<ICombatant> units = new List<ICombatant>();

        foreach(var node in grid.GetNodesInRadius(center, radius))
        {
            ICombatant unit = grid.GetOccupant(node.gridPos);

            if(unit != null)
                units.Add(unit);
        }

        return units;
    }

    bool IsEnemy(ICombatant a, ICombatant b)
    {
        return a.IsPlayerControlled() != b.IsPlayerControlled();
    }

    bool IsAlly(ICombatant a, ICombatant b)
    {
        return a.IsPlayerControlled() == b.IsPlayerControlled() && a != b;
    }

    public List<ICombatant> GetValidTargets(Ability ability, ICombatant user)
    {
        List<ICombatant> validTargets = new List<ICombatant>();
        List<ICombatant> all = CombatManager.Instance.GetCombatants();

        // Hard rule: Heal highlights only player Box
        if (ability is HealAbility)
        {
            ICombatant player = FindPlayerBoxCombatant();
            if (player != null && !player.IsDead())
                validTargets.Add(player);
            return validTargets;
        }

        foreach (ICombatant c in all)
        {
            if (c == null || c.IsDead()) continue;

            switch (ability.targetingMode)
            {
                case TargetingMode.Self:
                    if (c == user) validTargets.Add(c);
                    break;
                case TargetingMode.Ally:
                    if (IsAlly(user, c)) validTargets.Add(c);
                    break;
                case TargetingMode.AllyOrSelf:
                    if (c == user || IsAlly(user, c)) validTargets.Add(c);
                    break;
                case TargetingMode.Enemy:
                    if (IsEnemy(user, c)) validTargets.Add(c);
                    break;
                case TargetingMode.Area:
                    validTargets.Add(c);
                    break;
            }
        }

        return validTargets;
    }

    private ICombatant FindPlayerBoxCombatant()
    {
        if (PartyManager.Instance != null && PartyManager.Instance.ActiveMember != null)
            return PartyManager.Instance.ActiveMember as ICombatant;
        return null;
    }

    public void HighlightValidTargets(Ability ability, ICombatant user)
    {
        Debug.Log("[HighlightValidTargets] Starting");
        ClearTargetHighlights();
        Debug.Log("[HighlightValidTargets] Cleared highlights");

        List<ICombatant> targets = GetValidTargets(ability, user);
        Debug.Log($"[HighlightValidTargets] Got {targets?.Count ?? 0} valid targets");

        if (targets == null || targets.Count == 0)
        {
            Debug.LogWarning("[HighlightValidTargets] No targets found!");
            return;
        }

        foreach (ICombatant target in targets)
        {
            Debug.Log($"[HighlightValidTargets] Processing target: {target?.Name ?? "null"}");

            if (target == null || target.IsDead())
            {
                Debug.Log($"[HighlightValidTargets] Target is null or dead, skipping");
                 continue;
            }

            // Multi-tile safe
            List<Vector3Int> cells = target.GetOccupiedCells();
            Debug.Log($"[HighlightValidTargets] Target {target.Name} has {cells?.Count ?? 0} occupied cells");

            if (cells == null || cells.Count == 0)
            {
                // fallback for older units
                cells = new List<Vector3Int> { grid.WorldToGrid(target.GetWorldPosition()) };
                Debug.Log($"[HighlightValidTargets] Used fallback cell");
            }

            foreach (Vector3Int pos in cells)
            {
                TileVisual visual = grid.GetTileVisual(pos);
                Debug.Log($"[HighlightValidTargets] Cell {pos}: visual={visual?.gameObject?.name ?? "null"}");

                if (visual != null && !highlightedVisuals.Contains(visual))
                {
                    visual.Highlight();
                    highlightedVisuals.Add(visual);
                    Debug.Log($"[HighlightValidTargets] Highlighted {visual.gameObject.name}");
                }
            }
        }

        Debug.Log($"[HighlightValidTargets] Completed. Total highlighted: {highlightedVisuals.Count}");
    }

    public void ClearTargetHighlights()
    {
        foreach (TileVisual visual in highlightedVisuals)
        {
              visual.ClearHighlight();
        }

        highlightedVisuals.Clear();
    }

    public void RemoveHighlightAt(Vector3Int gridPos)
    {
        TileVisual visual = grid.GetTileVisual(gridPos);

        if (visual == null)
            return;

        if (highlightedVisuals.Contains(visual))
        {
            visual.ClearHighlight();
            highlightedVisuals.Remove(visual);
        }
    }

    public void HighlightAOE(Vector3Int center, int radius)
    {
        ClearTargetHighlights();

        List<GridNode> nodes = grid.GetNodesInRadius(center, radius);

        foreach (GridNode node in nodes)
        {
            TileVisual visual = grid.GetTileVisual(node.gridPos);

            if (visual != null)
            {
                visual.Highlight();
                highlightedVisuals.Add(visual);
            }
        }
    }

    public void ShowAOEPreview(Ability ability, Vector3Int centerGridPos)
    {
        if (ability.radius <= 0)
            return; // No AOE

        // Get all nodes in radius
        List<GridNode> nodesInRadius = grid.GetNodesInRadius(centerGridPos, ability.radius);

        // Clear previous highlights
        ClearTargetHighlights();

        // Highlight all affected tiles
        foreach (GridNode node in nodesInRadius)
        {
            TileVisual visual = grid.GetTileVisual(node.gridPos);
            if (visual != null)
            {
                visual.Highlight();
                highlightedVisuals.Add(visual);
            }
        }
    }

    public List<Vector3Int> GetCellsInCone(Vector3Int origin, Vector3Int targetCell, SpellDefinition spell)
    {
        List<Vector3Int> cells = new();

        if (spell.coneLength <= 0)
            return cells;

            // Direction from origin to target
        Vector3 direction = (grid.GridToWorld(targetCell) - grid.GridToWorld(origin)).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        float coneHalfAngle = spell.coneAngleDegrees / 2f;

        Debug.Log($"[GetCellsInCone] Origin: {origin}, Target: {targetCell}, Angle: {angle}, HalfAngle: {coneHalfAngle}, Length: {spell.coneLength}");


        // Get all nodes and check if they're in cone
        for (int x = origin.x - spell.coneLength; x <= origin.x + spell.coneLength; x++)
        {
            for (int y = origin.y - spell.coneLength; y <= origin.y + spell.coneLength; y++)
            {
                Vector3Int cell = new(x, y, 0);

                // EXCLUDE THE ORIGIN CELL
                if (cell == origin)
                    continue;

                if (!grid.IsInBounds(cell)) continue;

                Vector3 toCell = grid.GridToWorld(cell) - grid.GridToWorld(origin);
                float distance = toCell.magnitude;

                // Check distance first
                if (distance > spell.coneLength)
                    continue;

                    // Then check angle
                Vector3 toCellNormalized = toCell.normalized;
                float cellAngle = Mathf.Atan2(toCellNormalized.y, toCellNormalized.x) * Mathf.Rad2Deg;
                float angleDiff = Mathf.DeltaAngle(angle, cellAngle);

                Debug.Log($"  Cell {cell}: distance={distance:F2}, cellAngle={cellAngle:F1}, angleDiff={angleDiff:F1}, inCone={Mathf.Abs(angleDiff) <= coneHalfAngle}");
                if (Mathf.Abs(angleDiff) <= coneHalfAngle)
                    cells.Add(cell);
            }
        }
      Debug.Log($"[GetCellsInCone] Total cells: {cells.Count}");
      return cells;
  }

}
