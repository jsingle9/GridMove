using UnityEngine;

public interface INPCInteractable : IInteractable
{
    string GetNPCName();
    DialogData GetDialog();
}
