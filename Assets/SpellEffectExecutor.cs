using UnityEngine;

public static class SpellEffectExecutor
{
    public static AbilityResult ApplyDamage(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        if (target.primaryTarget == null)
        {
            return AbilityResult.CreateFailure("No target to damage.");
        }

        int slotLevel = 0;
        int baseSlotLevel = definition.spellLevel;
        int baseDamage = DiceRoller.Roll(definition.damageDice);
        int upcastDamage = 0;

        if (slotLevel > baseSlotLevel && !string.IsNullOrEmpty(definition.upcastDamageBonus))
        {
            int extraLevels = slotLevel - baseSlotLevel;
            for (int i = 0; i < extraLevels; i++)
                upcastDamage += DiceRoller.Roll(definition.upcastDamageBonus);
        }

        int totalDamage = baseDamage + upcastDamage;
        target.primaryTarget.TakeDamage(totalDamage);

        // Show damage telegraph
        DamageTelegraphSystem telegraphSystem = Object.FindFirstObjectByType<DamageTelegraphSystem>();
        if (telegraphSystem != null)
        {
            telegraphSystem.ShowDamageTelegraph(target.primaryTarget, totalDamage, definition.telegraphStyle, 1f);
        }

        // Log to combat UI
        CombatUIManager.Instance?.LogAbilityDamage(
            user.Name,
            definition.displayName,
            target.primaryTarget.Name,
            totalDamage,
            definition.damageType
        );

        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyHeal(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        if (target.primaryTarget == null)
        {
            return AbilityResult.CreateFailure("No target to heal.");
        }

        int amount = DiceRoller.Roll(definition.damageDice);
        target.primaryTarget.Heal(amount);

        // Log to combat UI
        CombatUIManager.Instance?.AddLog(
            $"{user.Name} casts {definition.displayName} on {target.primaryTarget.Name}. {target.primaryTarget.Name} heals {amount} HP."
        );

        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyAreaDamage(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        Debug.Log($"[ApplyAreaDamage] Called with {target.unitsInArea?.Count ?? 0} units");

        if (target.unitsInArea == null || target.unitsInArea.Count == 0)
        {
            return AbilityResult.CreateFailure("No targets in the area.");
        }

        int amount = DiceRoller.Roll(definition.damageDice);
        Debug.Log($"[ApplyAreaDamage] Damage roll: {amount}");

        for (int i = 0; i < target.unitsInArea.Count; i++)
        {
            ICombatant unit = target.unitsInArea[i];
            Debug.Log($"[ApplyAreaDamage] Iteration {i}: unit={unit?.ToString() ?? "null"}");

            if (unit != null)
            {
                Debug.Log($"[ApplyAreaDamage] Damaging {unit.ToString()} for {amount}");
                unit.TakeDamage(amount);

                // Log each target hit
                CombatUIManager.Instance?.LogAbilityDamage(
                    user.Name,
                    definition.displayName,
                    unit.Name,
                    amount,
                    definition.damageType
                );
            }
        }

        Debug.Log($"[ApplyAreaDamage] Finished");
        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyBuff(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        Debug.Log($"[ApplyBuff] Called for spell: {definition.displayName}");

        if (target.primaryTarget == null)
        {
            Debug.Log("[ApplyBuff] No primary target!");
            return AbilityResult.CreateFailure("No target to buff.");
        }

        Debug.Log($"[ApplyBuff] Target: {target.primaryTarget.Name}");

        string buffType = string.IsNullOrEmpty(definition.damageType)
            ? "unknown"
            : definition.damageType.ToLowerInvariant();

        Debug.Log($"[ApplyBuff] Buff type from spell: {buffType}");

        int duration = definition.Duration;

        StatusEffect buff = buffType switch
        {
            "movement_bonus" => new MovementBuff(definition.MovementBonus, duration),
            "armor_bonus" => new ArmorClassBuff(definition.ArmorBonus, duration),
            _ => null
        };

        if (buff == null)
        {
            Debug.Log($"[ApplyBuff] Unknown buff type: {buffType}");
            return AbilityResult.CreateFailure($"Unknown buff type: {buffType}");
        }

        Debug.Log($"[ApplyBuff] Applying {buff.Name} to {target.primaryTarget.Name}");
        target.primaryTarget.AddStatus(buff);

        // Log to combat UI
        CombatUIManager.Instance?.AddLog(
            $"{user.Name} casts {definition.displayName} on {target.primaryTarget.Name}. {buff.Name} applied for {duration} turns."
        );

        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyDebuff(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        Debug.Log($"[ApplyDebuff] Called for spell: {definition.displayName}");

        if (target.primaryTarget == null)
        {
            Debug.Log("[ApplyDebuff] No primary target!");
            return AbilityResult.CreateFailure("No target to debuff.");
        }

        Debug.Log($"[ApplyDebuff] Target: {target.primaryTarget.Name}, Requires Save: {definition.requiresSave}");

        // Check if this debuff requires a save
        if (definition.requiresSave)
        {
            int dc = SavingThrowUtility.CalculateCasterDC(user);
            Debug.Log($"[ApplyDebuff] Calculated DC from caster {user.Name}: {dc}");

            if (SavingThrowUtility.PassesSave(target.primaryTarget, dc, definition.saveAbility, out int roll, out int mod, out int total))
            {
                // Save succeeded - no effect
                Debug.Log($"[ApplyDebuff] {target.primaryTarget.Name} saved against {definition.displayName} (rolled {roll}+{mod}={total}, needed {dc})");

                // Log the save success
                CombatUIManager.Instance?.AddLog(
                    $"{user.Name} casts {definition.displayName} on {target.primaryTarget.Name}. {target.primaryTarget.Name} saves against it!"
                );

                return AbilityResult.CreateSuccess();
            }

            Debug.Log($"[ApplyDebuff] {target.primaryTarget.Name} failed save against {definition.displayName} (rolled {roll}+{mod}={total}, needed {dc})");
        }

        // Apply the debuff
        string debuffType = string.IsNullOrEmpty(definition.damageType)
            ? "weakness"
            : definition.damageType.ToLowerInvariant();

        Debug.Log($"[ApplyDebuff] Debuff type from spell: {debuffType}");

        int duration = definition.Duration;

        StatusEffect debuff = debuffType switch
        {
            "weakness" => new Weakness(definition.DamageAmount, duration),
            "movement_reduction" => new MovementReduction(definition.MovementReduction, duration),
            _ => null
        };

        if (debuff == null)
        {
            Debug.Log($"[ApplyDebuff] Unknown debuff type: {debuffType}");
            return AbilityResult.CreateFailure($"Unknown debuff type: {debuffType}");
        }

        Debug.Log($"[ApplyDebuff] Applying {debuff.Name} to {target.primaryTarget.Name}");
        target.primaryTarget.AddStatus(debuff);

        // Log to combat UI
        CombatUIManager.Instance?.AddLog(
            $"{user.Name} casts {definition.displayName} on {target.primaryTarget.Name}. {debuff.Name} applied for {duration} turns."
        );

        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyStatus(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        return AbilityResult.CreateFailure(
            "Status effects are not implemented yet."
        );
    }

    public static AbilityResult ApplyTeleport(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        return AbilityResult.CreateFailure(
            "Teleport effects are not implemented yet."
        );
    }

    public static AbilityResult ApplyUtility(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        return AbilityResult.CreateFailure(
            "Utility effects are not implemented yet."
        );
    }

    public static AbilityResult ApplyAttackWithSave(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        Debug.Log($"[ApplyAttackWithSave] ========== CALLED ==========");
        Debug.Log($"[ApplyAttackWithSave] Spell: {definition?.displayName ?? "NULL"}");
        Debug.Log($"[ApplyAttackWithSave] Caster: {user?.Name ?? "NULL"}");
        Debug.Log($"[ApplyAttackWithSave] Target: {target?.primaryTarget?.Name ?? "NULL"}");
        Debug.Log($"[ApplyAttackWithSave] TargetData is null: {target == null}");
        Debug.Log($"[ApplyAttackWithSave] TargetData.primaryTarget is null: {target?.primaryTarget == null}");

        if (target.primaryTarget == null)
        {
            Debug.Log($"[ApplyAttackWithSave] FAILED: No target");
            return AbilityResult.CreateFailure("No target for spell.");
        }

        // AttackWithSave does a saving throw, not an attack roll
        int dc = SavingThrowUtility.CalculateCasterDC(user);
        Debug.Log($"[ApplyAttackWithSave] DC calculated: {dc}");

        bool saveResult = SavingThrowUtility.PassesSave(target.primaryTarget, dc, definition.saveAbility, out int roll, out int mod, out int total);
        Debug.Log($"[ApplyAttackWithSave] Save roll: {roll} + {mod} = {total} vs DC {dc}. Save: {(saveResult ? "SUCCESS" : "FAIL")}");

        if (saveResult)
        {
            // Save succeeded - half damage or no effect
            Debug.Log($"[ApplyAttackWithSave] Target saved!");

            int baseDamage = DiceRoller.Roll(definition.damageDice);
            int halfDamage = baseDamage / 2;
            Debug.Log($"[ApplyAttackWithSave] Base damage roll: {baseDamage}, Half damage: {halfDamage}");

            target.primaryTarget.TakeDamage(halfDamage);
            Debug.Log($"[ApplyAttackWithSave] Applied {halfDamage} half damage to {target.primaryTarget.Name}");

            CombatUIManager.Instance?.AddLog(
                $"{user.Name} casts {definition.displayName} on {target.primaryTarget.Name}. {target.primaryTarget.Name} saves for half damage ({halfDamage})."
            );

            return AbilityResult.CreateSuccess();
        }

        // Save failed - full damage
        Debug.Log($"[ApplyAttackWithSave] Target failed save!");

        int damage = DiceRoller.Roll(definition.damageDice);
        Debug.Log($"[ApplyAttackWithSave] Damage roll: {damage}");

        target.primaryTarget.TakeDamage(damage);
        Debug.Log($"[ApplyAttackWithSave] Applied {damage} damage to {target.primaryTarget.Name}");

        // Show damage telegraph
        DamageTelegraphSystem telegraphSystem = Object.FindFirstObjectByType<DamageTelegraphSystem>();
        if (telegraphSystem != null)
        {
            Debug.Log($"[ApplyAttackWithSave] Showing damage telegraph");
            telegraphSystem.ShowDamageTelegraph(target.primaryTarget, damage, definition.telegraphStyle, 1f);
        }
        else
        {
            Debug.LogWarning($"[ApplyAttackWithSave] DamageTelegraphSystem not found!");
        }

        CombatUIManager.Instance?.LogAbilityDamage(
            user.Name,
            definition.displayName,
            target.primaryTarget.Name,
            damage,
            definition.damageType
        );

        Debug.Log($"[ApplyAttackWithSave] ========== COMPLETE ==========");
        return AbilityResult.CreateSuccess();
    }

    public static AbilityResult ApplyDamageWithToHit(
        ICombatant user,
        TargetData target,
        SpellDefinition definition
    )
    {
        Debug.Log($"[ApplyDamageWithToHit] ========== CALLED ==========");
        Debug.Log($"[ApplyDamageWithToHit] Spell: {definition?.displayName ?? "NULL"}");
        Debug.Log($"[ApplyDamageWithToHit] Caster: {user?.Name ?? "NULL"}");
        Debug.Log($"[ApplyDamageWithToHit] Target: {target?.primaryTarget?.Name ?? "NULL"}");
        Debug.Log($"[ApplyDamageWithToHit] TargetData is null: {target == null}");
        Debug.Log($"[ApplyDamageWithToHit] TargetData.primaryTarget is null: {target?.primaryTarget == null}");

        if (target.primaryTarget == null)
        {
            Debug.Log($"[ApplyDamageWithToHit] FAILED: No target");
            return AbilityResult.CreateFailure("No target for spell attack.");
        }

        // Roll attack: d20 + spell casting modifier + proficiency
        int roll = DiceRoller.RollD20();
        int spellCastingMod = GetSpellCastingModifier(user);
        int proficiencyBonus = GetProficiencyBonus(user);
        int attackTotal = roll + spellCastingMod + proficiencyBonus;

        Debug.Log($"[ApplyDamageWithToHit] Attack roll: {roll}");
        Debug.Log($"[ApplyDamageWithToHit] Spell casting mod: {spellCastingMod}");
        Debug.Log($"[ApplyDamageWithToHit] Proficiency bonus: {proficiencyBonus}");
        Debug.Log($"[ApplyDamageWithToHit] Total attack: {attackTotal}");
        Debug.Log($"[ApplyDamageWithToHit] Target AC: {target.primaryTarget.ArmorClass}");

        bool critical = roll == 20;
        bool hit = critical || attackTotal >= target.primaryTarget.ArmorClass;

        Debug.Log($"[ApplyDamageWithToHit] Critical: {critical}");
        Debug.Log($"[ApplyDamageWithToHit] Hit: {hit}");

        // Log to combat UI - miss
        if (!hit)
        {
            Debug.Log($"[ApplyDamageWithToHit] MISS!");
            CombatUIManager.Instance?.LogAttack(
                user.Name,
                target.primaryTarget.Name,
                false,
                roll,
                attackTotal,
                target.primaryTarget.ArmorClass
            );
            Debug.Log($"[ApplyDamageWithToHit] ========== COMPLETE (MISS) ==========");
            return AbilityResult.CreateSuccess();
        }

        // Roll damage
        int baseDamage = DiceRoller.Roll(definition.damageDice);
        int damage = baseDamage;

        Debug.Log($"[ApplyDamageWithToHit] Base damage roll: {baseDamage}");

        if (critical)
        {
            Debug.Log($"[ApplyDamageWithToHit] CRITICAL HIT!");
            damage *= 2;
            Debug.Log($"[ApplyDamageWithToHit] Doubled damage: {damage}");
        }

        Debug.Log($"[ApplyDamageWithToHit] Final damage: {damage}");
        target.primaryTarget.TakeDamage(damage);
        Debug.Log($"[ApplyDamageWithToHit] Applied {damage} damage to {target.primaryTarget.Name}");

        // Show damage telegraph
        DamageTelegraphSystem telegraphSystem = Object.FindFirstObjectByType<DamageTelegraphSystem>();
        if (telegraphSystem != null)
        {
            Debug.Log($"[ApplyDamageWithToHit] Showing damage telegraph");
            telegraphSystem.ShowDamageTelegraph(target.primaryTarget, damage, definition.telegraphStyle, 1f);
        }
        else
        {
            Debug.LogWarning($"[ApplyDamageWithToHit] DamageTelegraphSystem not found!");
        }

        // Log to combat UI - hit
        CombatUIManager.Instance?.LogAttack(
            user.Name,
            target.primaryTarget.Name,
            true,
            roll,
            attackTotal,
            target.primaryTarget.ArmorClass,
            damage
        );

        Debug.Log($"[ApplyDamageWithToHit] ========== COMPLETE (HIT) ==========");
        return AbilityResult.CreateSuccess();
    }

    private static int GetSpellCastingModifier(ICombatant user)
    {
        Debug.Log($"[GetSpellCastingModifier] Getting modifier for {user?.Name ?? "NULL"}");

        if (user is BoxMover boxMover)
        {
            CharacterSheet sheet = boxMover.Sheet;
            Debug.Log($"[GetSpellCastingModifier] Sheet: {(sheet != null ? "FOUND" : "NULL")}");

            if (sheet != null)
            {
                string classId = sheet.ClassId;
                Debug.Log($"[GetSpellCastingModifier] ClassId: {classId}");

                if (classId.Contains("Mage"))
                {
                    int intMod = sheet.Scores.ModINT;
                    Debug.Log($"[GetSpellCastingModifier] Mage detected, INT mod: {intMod}");
                    return intMod;
                }
                else if (classId.Contains("Mystic"))
                {
                    int wisMod = sheet.Scores.ModWIS;
                    Debug.Log($"[GetSpellCastingModifier] Mystic detected, WIS mod: {wisMod}");
                    return wisMod;
                }
                else
                {
                    Debug.LogWarning($"[GetSpellCastingModifier] Unknown class: {classId}");
                }
            }
        }
        else
        {
            Debug.LogWarning($"[GetSpellCastingModifier] User is not BoxMover, it's {user?.GetType().Name ?? "NULL"}");
        }

        Debug.Log($"[GetSpellCastingModifier] Returning default modifier: 0");
        return 0;
    }

    private static int GetProficiencyBonus(ICombatant user)
    {
        Debug.Log($"[GetProficiencyBonus] Getting bonus for {user?.Name ?? "NULL"}");

        if (user is BoxMover boxMover)
        {
            CharacterSheet sheet = boxMover.Sheet;
            Debug.Log($"[GetProficiencyBonus] Sheet: {(sheet != null ? "FOUND" : "NULL")}");

            if (sheet != null)
            {
                int level = sheet.Level;
                Debug.Log($"[GetProficiencyBonus] Level: {level}");

                int bonus = 2;
                if (level >= 17) bonus = 5;
                else if (level >= 13) bonus = 4;
                else if (level >= 9) bonus = 3;
                else if (level >= 5) bonus = 2;
                else bonus = 2;

                Debug.Log($"[GetProficiencyBonus] Proficiency bonus: {bonus}");
                return bonus;
            }
        }
        else
        {
            Debug.LogWarning($"[GetProficiencyBonus] User is not BoxMover, it's {user?.GetType().Name ?? "NULL"}");
        }

        Debug.Log($"[GetProficiencyBonus] Returning default bonus: 2");
        return 2;
    }
}
