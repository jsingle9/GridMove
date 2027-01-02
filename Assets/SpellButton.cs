using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// Individual spell button in the spell selection panel.
/// Displays spell name, level, and triggers selection callback.
/// </summary>
public class SpellButton : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI spellNameText;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private Image spellIcon;

    private SpellAbility spell;
    private int slotIndex;
    private Action<SpellAbility, int> onSelected;
    public void Setup(SpellAbility spellAbility, int slot, Action<SpellAbility, int> callback)
    {
        spell = spellAbility;
        slotIndex = slot;
        onSelected = callback;

        if (costText != null)
        {
            // Display spell level or cost info ABOVE the spell name
            int level = spell.GetSpellLevel();
            if (level == 0)
                costText.text = "Cantrip";
            else
                costText.text = $"Level {level}";

            // Position cost/level label at the TOP
            RectTransform costRect = costText.GetComponent<RectTransform>();
            if (costRect != null)
            {
                costRect.anchoredPosition = new Vector2(0, 20);  // Higher on button
                costRect.sizeDelta = new Vector2(140, 20);
            }
        }

        if (spellNameText != null)
        {
            spellNameText.text = spell.AbilityName;

            // Position spell name BELOW the level
            RectTransform nameRect = spellNameText.GetComponent<RectTransform>();
            if (nameRect != null)
            {
                nameRect.anchoredPosition = new Vector2(0, -8);  // Lower on button
            }
        }

        if (button != null)
            button.onClick.AddListener(OnButtonClicked);

        Debug.Log($"[SpellButton] Setup: {spell.AbilityName} at slot {slot}");
    }

    private void OnButtonClicked()
    {
        onSelected?.Invoke(spell, slotIndex);
    }
}
