using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Base interface for enemy behavior strategies.
/// Each strategy defines how an enemy decides what action to take.
/// </summary>
public interface IEnemyBehaviorStrategy
{
    /// <summary>
    /// Called each turn to decide what action the enemy should take.
    /// Returns the ability to use and target data.
    /// </summary>
    (Ability chosenAbility, TargetData targetData) DecideAction(Enemy enemy, ICombatant target);

    /// <summary>
    /// Optional: Called at the start of the enemy's turn for any pre-turn logic
    /// </summary>
    void OnTurnStart(Enemy enemy) { }

    /// <summary>
    /// Get a readable name for this behavior
    /// </summary>
    string GetBehaviorName();
}

public enum BehaviorType
{
    Aggressive,
    Defensive,
    Ranged,
    Support,
    Boss,
    Custom
}
