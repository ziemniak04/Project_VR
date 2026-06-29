using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

public class MagicRangeModeSelector : MonoBehaviour
{
    [SerializeField] private string ritualArenaSceneName = "SampleScene";
    [SerializeField] private string fallingBoxSceneName = "FallingBoxLevel";

    private readonly List<XRInputDevice> controllerDevices = new List<XRInputDevice>();
    private bool primaryWasPressed;
    private bool secondaryWasPressed;
    private bool menuWasPressed;

    private void Start()
    {
        MagicRangeSpaceBackground.Apply();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
            {
                LoadScene(ritualArenaSceneName);
            }
            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
            {
                LoadScene(fallingBoxSceneName);
            }
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                QuitGame();
            }
        }

        bool primaryPressed = IsAnyControllerButtonPressed(XRCommonUsages.primaryButton);
        bool secondaryPressed = IsAnyControllerButtonPressed(XRCommonUsages.secondaryButton);
        bool menuPressed = IsAnyControllerButtonPressed(XRCommonUsages.menuButton);
        if (primaryPressed && !primaryWasPressed)
        {
            LoadScene(ritualArenaSceneName);
        }
        if (secondaryPressed && !secondaryWasPressed)
        {
            LoadScene(fallingBoxSceneName);
        }
        if (menuPressed && !menuWasPressed)
        {
            QuitGame();
        }

        primaryWasPressed = primaryPressed;
        secondaryWasPressed = secondaryPressed;
        menuWasPressed = menuPressed;
    }

    private void OnGUI()
    {
        float panelWidth = Mathf.Clamp(Screen.width - 48f, 280f, 560f);
        float panelHeight = Mathf.Clamp(Screen.height - 48f, 320f, 420f);
        Rect panel = new Rect((Screen.width - panelWidth) * 0.5f, (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);

        GUI.Box(panel, GUIContent.none);
        GUILayout.BeginArea(new Rect(panel.x + 24f, panel.y + 22f, panel.width - 48f, panel.height - 44f));

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.fontSize = 34;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.normal.textColor = Color.white;

        GUIStyle hintStyle = new GUIStyle(GUI.skin.label);
        hintStyle.alignment = TextAnchor.MiddleCenter;
        hintStyle.fontSize = 16;
        hintStyle.normal.textColor = new Color(0.78f, 0.9f, 1f);

        GUIStyle buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = 22;
        buttonStyle.fixedHeight = Mathf.Clamp((panel.height - 186f) / 3f, 44f, 56f);

        GUILayout.Label("Choose Range Mode", titleStyle, GUILayout.Height(48f));
        GUILayout.Space(16f);

        if (GUILayout.Button("1  Ritual Arena", buttonStyle))
        {
            LoadScene(ritualArenaSceneName);
        }

        GUILayout.Space(10f);

        if (GUILayout.Button("2  Falling Box", buttonStyle))
        {
            LoadScene(fallingBoxSceneName);
        }

        GUILayout.Space(10f);

        if (GUILayout.Button("Esc  Exit", buttonStyle))
        {
            QuitGame();
        }

        GUILayout.FlexibleSpace();
        GUILayout.Label("XR controllers: primary = Ritual, secondary = Falling Box, menu = Exit", hintStyle, GUILayout.Height(44f));
        GUILayout.EndArea();
    }

    private bool IsAnyControllerButtonPressed(InputFeatureUsage<bool> usage)
    {
        controllerDevices.Clear();
        InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, controllerDevices);
        for (int i = 0; i < controllerDevices.Count; i++)
        {
            XRInputDevice device = controllerDevices[i];
            if (!device.isValid)
            {
                continue;
            }

            if (device.TryGetFeatureValue(usage, out bool pressed) && pressed)
            {
                return true;
            }
        }

        return false;
    }

    private static void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
