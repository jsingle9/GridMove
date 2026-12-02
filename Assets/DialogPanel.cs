using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.EventSystems;

public class DialogPanel : MonoBehaviour
{
    public static DialogPanel Instance { get; private set; }

    [SerializeField] private GameObject dialogPanelGO;
    [SerializeField] private TextMeshProUGUI npcNameText;
    [SerializeField] private TextMeshProUGUI dialogText;
    [SerializeField] private Transform choicesContainer;
    [SerializeField] private GameObject choicePrefab;
    [SerializeField] private Button closeButton;  // <-- NEW: Assign the close button in inspector

    private DialogData currentDialog;
    private List<GameObject> choiceButtons = new List<GameObject>();
    private int selectedChoiceIndex = 0;
    private bool isDialogOpen = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Debug.Log("[DialogPanel] DialogPanel.Instance initialized!");
    }

    void Start()
    {
        if (dialogPanelGO != null)
            dialogPanelGO.SetActive(false);

        // Wire up close button if assigned
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseDialog);
    }

    void Update()
    {
        if (!isDialogOpen)
            return;

        // Arrow keys to navigate choices
        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            selectedChoiceIndex--;
            if (selectedChoiceIndex < 0)
                selectedChoiceIndex = choiceButtons.Count - 1;
            UpdateChoiceHighlight();
        }

        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            selectedChoiceIndex++;
            if (selectedChoiceIndex >= choiceButtons.Count)
                selectedChoiceIndex = 0;
            UpdateChoiceHighlight();
        }

        // Enter to select choice
        if (Input.GetKeyDown(KeyCode.Return))
        {
            SelectChoice(selectedChoiceIndex);
        }

        // Escape to close dialog
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseDialog();
        }
    }

    public void ShowDialog(DialogData dialog)
    {
        if (dialog == null)
        {
            Debug.LogWarning("[DialogPanel] Dialog is null!");
            return;
        }

        currentDialog = dialog;
        isDialogOpen = true;
        selectedChoiceIndex = 0;

        // Clear EventSystem focus so our button can be clicked
        EventSystem.current.SetSelectedGameObject(null);

        // Show panel
        if (dialogPanelGO != null)
            dialogPanelGO.SetActive(true);

        // Set NPC name
        if (npcNameText != null)
            npcNameText.text = dialog.npcName;

        // Set dialog text
        if (dialogText != null)
            dialogText.text = dialog.initialText;

        // Create choice buttons
        CreateChoices(dialog.choices);

        Debug.Log($"[DialogPanel] Showing dialog for {dialog.npcName}");
    }

    private void CreateChoices(List<DialogChoice> choices)
    {
        // Clear old choices
        foreach (var choiceGO in choiceButtons)
        {
            Destroy(choiceGO);
        }
        choiceButtons.Clear();

        if (choices == null || choices.Count == 0)
        {
            Debug.LogWarning("[DialogPanel] No choices in dialog!");
            return;
        }

        // Create new choice buttons
        for (int i = 0; i < choices.Count; i++)
        {
            GameObject choiceGO = Instantiate(choicePrefab, choicesContainer);
            Button choiceButton = choiceGO.GetComponent<Button>();
            TextMeshProUGUI choiceText = choiceGO.GetComponentInChildren<TextMeshProUGUI>();

            if (choiceText != null)
                choiceText.text = choices[i].text;

            int index = i;
            if (choiceButton != null)
                choiceButton.onClick.AddListener(() => SelectChoice(index));

            choiceButtons.Add(choiceGO);
        }

        UpdateChoiceHighlight();
    }

    private void UpdateChoiceHighlight()
    {
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            Button button = choiceButtons[i].GetComponent<Button>();
            if (button != null)
            {
                // Highlight selected choice
                ColorBlock colors = button.colors;
                if (i == selectedChoiceIndex)
                {
                    colors.normalColor = new Color(1f, 1f, 0.5f); // Yellow highlight
                }
                else
                {
                    colors.normalColor = Color.white;
                }
                button.colors = colors;
            }
        }
    }

    private void SelectChoice(int choiceIndex)
    {
        if (choiceIndex < 0 || choiceIndex >= currentDialog.choices.Count)
            return;

        DialogChoice choice = currentDialog.choices[choiceIndex];

        // Show response
        if (dialogText != null)
            dialogText.text = choice.responseText;

        // Clear old choices
        foreach (var choiceGO in choiceButtons)
        {
            Destroy(choiceGO);
        }
        choiceButtons.Clear();

        selectedChoiceIndex = 0;

        Debug.Log("[DialogPanel] Response shown. Close button remains visible.");
    }

    public void CloseDialog()
    {
        CancelInvoke(nameof(CloseDialog)); // Cancel any pending close

        isDialogOpen = false;

        if (dialogPanelGO != null)
            dialogPanelGO.SetActive(false);

        currentDialog = null;
        choiceButtons.Clear();

        Debug.Log("[DialogPanel] Dialog closed");
    }

    public bool IsDialogOpen => isDialogOpen;
}
