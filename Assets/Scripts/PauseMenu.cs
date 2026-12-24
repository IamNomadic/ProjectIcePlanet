using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    public static bool GameIsPaused;
    public GameObject pauseMenu;
    public Button pause, unpause;
    public AudioSource Source;
    public AudioClip ButtonHover, ButtonPressed;
    private RebindMenuUI runtimeMenu;

    public void UseRuntimeMenu(RebindMenuUI controller)
    {
        runtimeMenu = controller;
        if (pause != null) pause.gameObject.SetActive(false);
        if (unpause != null) unpause.gameObject.SetActive(false);
        if (pauseMenu != null && !controller.transform.IsChildOf(pauseMenu.transform)) pauseMenu.SetActive(false);
        enabled = false;
    }

    private RebindMenuUI Menu()
    {
        if (runtimeMenu == null) runtimeMenu = Object.FindAnyObjectByType<RebindMenuUI>();
        return runtimeMenu;
    }

    public void closeMenu() => ResumeGame();
    public void Pause() { if (Menu() != null) Menu().ToggleMenu(); }
    public void ResumeGame() { if (Menu() != null) Menu().CloseMenu(); }
    public void OnHover() => Play(ButtonHover);
    public void OnPlayButton() { Play(ButtonPressed); ResumeGame(); }
    public void OnExitButton() { Play(ButtonPressed); if (Menu() != null) Menu().RequestExit(); }

    public void OnRestartButton()
    {
        Play(ButtonPressed);
        ResumeGame();
        Time.timeScale = 1;
        GameIsPaused = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void OnDeathExit()
    {
        Play(ButtonPressed);
        ResumeGame();
        Time.timeScale = 1;
        GameIsPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("Title");
    }

    private void Play(AudioClip clip)
    {
        if (Source != null && clip != null) Source.PlayOneShot(clip);
    }
}
