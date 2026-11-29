using OopsAllMonkeys.Multiplayer;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{

    public GameObject pauseMenu;
    public KeyCode pauseKey = KeyCode.Escape;
    public static bool isPaused;
    private bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetPause()
    {
        isPaused = false;
        Time.timeScale = 1f;
        if (InputManager.Instance != null && InputManager.Instance.actions != null)
            InputManager.Instance.ChangeInputMap(InputManager.InputType.Player);
    }

    void Start()
    {
        started = true;
        pauseMenu.SetActive(false);
    }

    private void OnDisable()
    {
        if (started) ResetPause();
    }

    void Update()
    {
        if (Input.GetKeyDown(pauseKey))
        {
            if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }
    }

    public void PauseGame()
    {
        pauseMenu.SetActive(true);
        Time.timeScale = PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode ? 1f : 0f;
        isPaused = true;
        if (InputManager.Instance != null) InputManager.Instance.ChangeInputMap(InputManager.InputType.UI);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        pauseMenu.SetActive(false);
        Time.timeScale = 1f;
        isPaused = false;
        if (InputManager.Instance != null) InputManager.Instance.ChangeInputMap(InputManager.InputType.Player);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // public void LoadMainMenu()
    // {
    //     Time.timeScale = 1f;
    //     SceneManager.LoadScene("MainMenu");
    // }

    public void QuitGame()
    {
        Application.Quit();
    }

    public void LeaveSession()
    {
        if (NetworkSession.Instance != null) NetworkSession.Instance.Leave();
    }
}
