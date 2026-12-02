using System;
using Mayday.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaydayBroadcast;

/// <summary>
/// Enter driven broadcast box. While a session is running, pressing Enter pops a native styled
/// input field; submitting pushes the typed text through <see cref="ChatRelay"/>, which delivers
/// it as a timed native notification to every client. Escape closes without sending.
/// </summary>
public sealed class ChatBox : MonoBehaviour
{
    private const string RootName = "MaydayBroadcastRoot";
    private const string RowName = "MaydayBroadcastRow";
    private const string LabelName = "MaydayBroadcastLabel";
    private const string FieldName = "MaydayBroadcastInput";

    private GameObject _root;
    private TMP_InputField _field;
    private bool _built;
    private bool _open;
    private bool _wantFocus;
    private bool _logged;

    private float _nextAllowed;

    public void Update()
    {
        try { ChatRelay.Tick(); Tick(); }
        catch (Exception e)
        {
            if (!_logged) { _logged = true; BroadcastLog.Warn($"chat box: {e.Message}"); }
        }
    }

    private void Tick()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (_open)
        {
            if (_wantFocus)
            {
                _wantFocus = false;
                try { _field.Select(); _field.ActivateInputField(); } catch { }
            }
            if (kb.escapeKey.wasPressedThisFrame) Close();
            return;
        }

        if (!kb.enterKey.wasPressedThisFrame) return;
        if (Time.unscaledTime < _nextAllowed) return;
        if (!CanOpen()) return;

        Open();
    }

    /// <summary>Only inside a live session with no menu / dialog covering the HUD.</summary>
    private static bool CanOpen()
    {
        try
        {
            if (!Mirror.NetworkServer.active && !Mirror.NetworkClient.active) return false;
            var root = UIRoot.Instance;
            if (root == null) return false;
            return root.TopScreen == null;
        }
        catch
        {
            return false;
        }
    }

    private void Open()
    {
        if (!_built) Build();
        if (_root == null || _field == null) return;

        _open = true;
        _wantFocus = true;
        _nextAllowed = Time.unscaledTime + 0.25f;

        _field.text = string.Empty;
        _root.SetActive(true);
    }

    private void Close()
    {
        _open = false;
        _wantFocus = false;
        _nextAllowed = Time.unscaledTime + 0.25f;

        try { if (_field != null) _field.DeactivateInputField(); } catch { }
        if (_root != null) _root.SetActive(false);
    }

    private void OnSubmit(string text)
    {
        if (!_open) return;

        Close();

        if (string.IsNullOrWhiteSpace(text)) return;
        if (!ChatRelay.Send(text)) BroadcastLog.Warn("broadcast could not be sent.");
    }

    private void Build()
    {
        _built = true;

        var root = UIRoot.Instance;
        if (root == null) return;

        var layer = root.PopupLayer;
        if (layer == null) return;

        var panel = UIF.Panel(layer, RootName, UITheme.HudPanel, UITheme.Radius, true, true);
        if (panel == null || panel.Root == null)
        {
            BroadcastLog.Warn("broadcast panel could not be created.");
            return;
        }

        var rt = panel.Root;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 260f);
        rt.sizeDelta = new Vector2(720f, 96f);

        var row = UIF.Row(rt, RowName, 56f, 16f, UIF.Pad(16));
        if (row == null) return;

        row.anchorMin = new Vector2(0f, 0.5f);
        row.anchorMax = new Vector2(1f, 0.5f);
        row.pivot = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = Vector2.zero;
        row.sizeDelta = new Vector2(-32f, 56f);

        UIF.Text(row, LabelName, "广播", UITheme.SizeBody, UITheme.HudText, TextAlignmentOptions.Left, false, false);

        _field = UIF.Input(row, FieldName, string.Empty, "输入要广播的内容，回车发送", 96,
            OnSubmit, 520f, 52f);
        if (_field == null)
        {
            BroadcastLog.Warn("broadcast input could not be created.");
            return;
        }

        try { _field.gameObject.AddComponent<UIInputFocus>(); }
        catch (Exception e) { BroadcastLog.Warn($"input focus unavailable: {e.Message}"); }

        _root = rt.gameObject;
        _root.SetActive(false);
    }
}
