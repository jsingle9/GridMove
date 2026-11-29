using UnityEngine;

public interface IDoorInteractable : IInteractable
{
    bool IsOpen { get; }
    void OpenDoor();
    void CloseDoor();
}
