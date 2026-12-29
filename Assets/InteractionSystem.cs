using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionSystem : MonoBehaviour
{
    public static InteractionSystem Instance { get; private set; }

    [SerializeField] private float interactionRange = 2f;
    private ICombatant player;
    private IInteractable nearestInteractable;
    private GridController grid;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        grid = FindFirstObjectByType<GridController>();

        if (PartyManager.Instance != null)
            player = PartyManager.Instance.ActiveMember as ICombatant;
    }

    private void Update()
    {
        if (GameStateManager.Instance?.CurrentGameState == GameState.FreeExplore)
        {
            UpdateNearbyInteractables();
        }
    }

    private void UpdateNearbyInteractables()
    {
        // Update player reference every frame
        if (PartyManager.Instance != null)
        {
            player = PartyManager.Instance.ActiveMember as ICombatant;
        }
        
        // make sure boxMover and Grid exist in this context
        if (player == null || grid == null)
            return;

        Vector3 playerPos = player.GetWorldPosition();

        // Find all doors nearby
        Door[] doors = FindObjectsByType<Door>(FindObjectsSortMode.None);

        // Find all NPCs nearby
        NPC[] npcs = FindObjectsByType<NPC>(FindObjectsSortMode.None);

        IInteractable closest = null;
        float closestDist = interactionRange;

        foreach (Door door in doors)
        {
            float dist = Vector3.Distance(playerPos, door.transform.position);
            if (dist < closestDist && door is IInteractable interactable)
            {
                closest = interactable;
                closestDist = dist;
            }
        }

        foreach (NPC npc in npcs)
        {
            float dist = Vector3.Distance(playerPos, npc.transform.position);
            if (dist < closestDist && npc is IInteractable interactable)
            {
                closest = interactable;
                closestDist = dist;
            }
        }

        nearestInteractable = closest;

        if (nearestInteractable != null)
        {
            Debug.Log($"Nearest interactable: {nearestInteractable}");
        }
    }

    /// <summary>
    /// PUBLIC: Called by InteractionInputHandler when F key is pressed
    /// </summary>
    public void AttemptInteraction()
    {
        if (nearestInteractable == null)
        {
            Debug.Log("No interactable nearby");
            return;
        }

        Debug.Log($"Interacting with: {nearestInteractable}");
        nearestInteractable.Interact(player);
    }

    /// <summary>
    /// PUBLIC: Check if there's an interactable in range (used by InteractionPromptUI)
    /// </summary>
    public bool HasInteractableInRange()
    {
        return nearestInteractable != null;
    }

    /// <summary>
    /// PUBLIC: Get the prompt text for the current interactable (used by InteractionPromptUI)
    /// </summary>
    public string GetCurrentInteractionPrompt()
    {
        if (nearestInteractable == null)
            return "Interact";

        // Return different prompts based on interactable type
        if (nearestInteractable is Door door)
            return "Open Door";
        else if (nearestInteractable is NPC npc)
            return $"Talk to {npc.NpcName}";

        return "Interact";
    }

    private void OnDrawGizmosSelected()
    {
        if (player != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(player.GetWorldPosition(), interactionRange);
        }
    }
}
