using UnityEngine;
using UnityEngine.SceneManagement;

public class ResetOnFall : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("The Y-position at which the scene will reload.")]
    [SerializeField] private float fallThreshold = -50f;

    private void Update()
    {
        if (transform.position.y < fallThreshold)
        {
            ReloadCurrentScene();
        }
    }

    private void ReloadCurrentScene()
    {
        // Gets the current active scene and reloads it by index
        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(currentSceneIndex);
    }
}