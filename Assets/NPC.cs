using UnityEngine;

public class NPC : MonoBehaviour, INPCInteractable
{
    [SerializeField] private string npcName = "Villager";
    [SerializeField] private float interactionRange = 1.5f;
    [SerializeField] private GridController gridController;

    private Vector3Int npcGridPosition;
    private SpriteRenderer spriteRenderer;

    [SerializeField] private DialogData dialog;
    public string NpcName => npcName;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (gridController == null)
        {
            gridController = FindFirstObjectByType<GridController>();
        }
    }

    void Start()
    {
        if (gridController == null)
        {
            gridController = FindFirstObjectByType<GridController>();
        }

        Vector3 spriteCenter = transform.position - new Vector3(0.5f, 0.5f, 0);
        npcGridPosition = gridController.WorldToGrid(spriteCenter);

        Debug.Log($"NPC '{npcName}' initialized at {npcGridPosition}");
    }

    public void Interact(ICombatant interactor)
    {
        Debug.Log($"NPC.Interact() called! Starting dialog with {npcName}");
        DialogPanel.Instance?.ShowDialog(dialog);
    }

    public Vector3Int GetGridPosition()
    {
        return npcGridPosition;
    }

    public float GetInteractionRange()
    {
        return interactionRange;
    }

    public string GetInteractionPrompt()
    {
        return $"talk to {npcName}";
    }

    public string GetNPCName()
    {
        return npcName;
    }

    public DialogData GetDialog()
    {
        return dialog;
    }
}
