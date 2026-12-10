using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using StarterAssets;

// Pause menu with a mouse-sensitivity slider.
// Put this on the PauseCanvas object (NOT on the panel, because the panel gets hidden).
// Requires the LookSensitivity field added to ThirdPersonController.cs.
public class PauseMenu : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("The panel that shows when paused.")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Slider sensitivitySlider;
    [Tooltip("Optional: text that shows the current sensitivity number.")]
    [SerializeField] private TMP_Text sensitivityValueText;

    [Header("Player")]
    [Tooltip("PlayerArmature")]
    [SerializeField] private ThirdPersonController playerController;
    [Tooltip("PlayerArmature")]
    [SerializeField] private StarterAssetsInputs playerInputs;

    [Header("Keys")]
    [SerializeField] private Key pauseKey = Key.Escape;
    [Tooltip("Backup key, because web browsers use Escape to release the mouse.")]
    [SerializeField] private Key alternatePauseKey = Key.P;

    [Header("Sensitivity")]
    [SerializeField] private float minSensitivity = 0.5f;
    [SerializeField] private float maxSensitivity = 10f;
    [SerializeField] private float defaultSensitivity = 3f;

    private const string SensitivityPrefKey = "LookSensitivity";

    public bool IsPaused { get; private set; }

    void Start()
    {
        // Load the saved sensitivity (or the default the first time).
        float saved = PlayerPrefs.GetFloat(SensitivityPrefKey, defaultSensitivity);

        if (sensitivitySlider != null)
        {
            sensitivitySlider.minValue = minSensitivity;
            sensitivitySlider.maxValue = maxSensitivity;
            sensitivitySlider.value = saved;
            sensitivitySlider.onValueChanged.AddListener(SetSensitivity);
        }

        SetSensitivity(saved);

        if (pausePanel != null) pausePanel.SetActive(false);
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current[pauseKey].wasPressedThisFrame ||
            Keyboard.current[alternatePauseKey].wasPressedThisFrame)
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    public void Pause()
    {
        IsPaused = true;
        if (pausePanel != null) pausePanel.SetActive(true);
        Time.timeScale = 0f;   // freezes movement, physics, projectiles

        // Stop the camera turning while the menu is open.
        if (playerInputs != null)
        {
            playerInputs.cursorInputForLook = false;
            playerInputs.cursorLocked = false;
            playerInputs.LookInput(Vector2.zero);
            playerInputs.MoveInput(Vector2.zero);
        }

        // Show the mouse so you can click the menu.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        IsPaused = false;
        if (pausePanel != null) pausePanel.SetActive(false);
        Time.timeScale = 1f;

        if (playerInputs != null)
        {
            playerInputs.cursorInputForLook = true;
            playerInputs.cursorLocked = true;
        }

        // Hide and lock the mouse again for playing.
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetSensitivity(float value)
    {
        if (playerController != null) playerController.LookSensitivity = value;
        PlayerPrefs.SetFloat(SensitivityPrefKey, value);   // remembered between play sessions
        if (sensitivityValueText != null) sensitivityValueText.text = value.ToString("0.0");
    }
}
