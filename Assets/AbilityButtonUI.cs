using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AbilityButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI abilityNameText;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private int abilitySlot;

    private Ability currentAbility;
    private BoxMover player;

    void Awake()
    {
        // Determine which button this is (0-3)
        Transform parent = transform.parent;
        for(int i = 0; i < parent.childCount; i++)
        {
            if(parent.GetChild(i) == transform)
            {
                abilitySlot = i;
                break;
            }
        }
    }


    void Start()
    {
        player = AbilityUI.Instance != null ? AbilityUI.Instance.player : null;

        if(button != null)
            button.onClick.AddListener(OnButtonClicked);
    }

    public void SetAbility(Ability ability, int slot)
    {
        Debug.Log($"SetAbility slot={slot} ability={(ability != null ? ability.AbilityName : "null")}");

        // Don't re-fetch player here; trust that AbilityUI is managing it
        if (AbilityUI.Instance != null)
        {
            currentAbility = ability;
            abilitySlot = slot;

            if (ability != null)
            {
                if(abilityNameText != null){
                    abilityNameText.text = $"[{slot + 1}] {ability.AbilityName}";
                    Debug.Log($"[SetAbility:TEXT] set to '{abilityNameText.text}' on {abilityNameText.name}");
                }
                if(costText != null)
                    costText.text = ability.CostType.ToString();

                if(button != null)
                {
                    // Use AbilityUI.Instance.player for consistency
                    bool canUse = AbilityUI.Instance.player != null && ability.CanUse(AbilityUI.Instance.player);
                    button.interactable = canUse;
                    Debug.Log($"[SetAbility] Button interactable={canUse}");
                }
            }
            else
            {
                if(abilityNameText != null){
                    abilityNameText.text = $"[{slot + 1}] Empty";
                    Debug.Log($"[SetAbility:TEXT] set to '{abilityNameText.text}' on {abilityNameText.name}");
                }
                if(costText != null)
                    costText.text = "";

                if(button != null)
                    button.interactable = false;
            }
        }
    }

    public void OnButtonClicked()
    {
        Debug.Log($"Button clicked. slot={abilitySlot}, ability={(currentAbility != null ? currentAbility.AbilityName : "null")}");
        if (AbilityUI.Instance != null)
            AbilityUI.Instance.TryActivateAbilitySlot(abilitySlot, "BUTTON");
    }
}
