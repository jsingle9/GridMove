using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DialogChoice
{
    public string text;
    public string responseText;
}

[System.Serializable]
public class DialogData
{
    public string npcName;
    public string initialText;
    public List<DialogChoice> choices = new List<DialogChoice>();
}
