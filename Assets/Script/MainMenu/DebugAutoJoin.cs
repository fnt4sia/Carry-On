using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Editor-only bootstrap for pressing Play straight in a level: with nobody joined, it creates
/// normal PlayerInputManager players with the production control schemes. It never adds to
/// players who joined in the lobby.
/// </summary>
[DefaultExecutionOrder(-200)]
public class DebugAutoJoin : MonoBehaviour
{
    [SerializeField, Range(1, 2)] private int keyboardPlayerCount = 2;

    private void Start()
    {
#if UNITY_EDITOR
        PlayerInputManager manager = PlayerSystem.Instance?.Manager;
        Keyboard keyboard = Keyboard.current;
        if (manager == null || keyboard == null)
        {
            Debug.LogError($"{nameof(DebugAutoJoin)} needs the Runtime/PlayerSystem prefab and a keyboard.");
            return;
        }

        // Only for Play pressed straight in a level. Players who came through the lobby are the
        // real roster: topping up a solo run to two would add a player nobody joined.
        if (PlayerInput.all.Count > 0)
            return;

        PlayerSystem.Instance.JoinPlayer(PlayerSystem.SchemeKeyboardLeft, keyboard);
        if (keyboardPlayerCount >= 2)
            PlayerSystem.Instance.JoinPlayer(PlayerSystem.SchemeKeyboardRight, keyboard);
#endif
    }
}
