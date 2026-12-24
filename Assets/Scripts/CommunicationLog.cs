using UnityEngine;

[CreateAssetMenu(menuName = "Permafrost/Communication Log")]
public class CommunicationLog : ScriptableObject
{
    [Tooltip("Stable, unique ID. Re-delivering the same ID does not duplicate the archive entry.")]
    public string id;
    public string sender;
    public string title;
    [TextArea(3, 20)] public string text;
    public AudioClip audioClip;
}
