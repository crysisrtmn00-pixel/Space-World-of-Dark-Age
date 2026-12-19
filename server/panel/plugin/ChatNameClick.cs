// A pilot's name clicked in the chat window goes into the chat input (user request 2026-12-18, with a screenshot: "при нажатии на
// никнейма сделай чтоб ник прибавился в чат чтоб смог адресоуватся к боту"): "Name, " at the end of what the input holds (not a second
// time while the name is there as an address), the input focused, the caret at its end. The server reads "Name, ..." as said to that
// pilot (bot/name_style.find: the bot answers, and its name's words are no part of the line: "Noob Master, hi" is no insult).
//
// 1.1.120 draws a message as plain text (UIChatSystem.BuildMessageText: "[channel] [TAG] Name time: \nmessage" in the row's Msg text;
// the old usernameClick| links come only from CreateMessageLine, which this client no longer calls), so nothing in the client reacts to a
// click on a name. It is read here the way the plugin's own windows read theirs: Unity's mouse, pressed on the Msg text of another
// pilot's row (the top thing under the mouse: not through a window or the player menu drawn above the chat) and released on it without
// moving (a drag scrolls the list), the letter under the press (TMP_TextUtilities) inside "[TAG] Name" (ChatNameText.NameRange). The
// client's own handling of that click is left as it was (the input loses the focus on the press, as before; it gets it back here).
// The avatar keeps its player menu and the clipboard copy (ChatCopyName.cs). A click made only through the event system (no real mouse)
// is not seen.
using System;
using System.Text;
using DarkOrbit;
using TMPro;
using UnityEngine;
using EventSystem = UnityEngine.EventSystems.EventSystem;           // (DarkOrbit has an EventSystem too)
using PointerEventData = UnityEngine.EventSystems.PointerEventData;
using RaycastResult = UnityEngine.EventSystems.RaycastResult;

namespace OpenOrbit;

public class ChatNameClick : MonoBehaviour
{
    public ChatNameClick(IntPtr p) : base(p) { }

    internal static BepInEx.Logging.ManualLogSource Log;
    static int presses, onName, added, already, tooLong, said;
    static string last = "";

    // the press on a name: the row's text, the row and its message, where; the name
    TMP_Text pressText;
    UIChatSystem.ChatMessageItemView pressRow;
    IntPtr pressMessage;
    Vector3 pressAt;
    string pressName;
    // after the click: the input's caret to the end once it has the focus (frames left)
    TMP_InputField caretInput;
    int caretFrames;
    bool selectAllWas;

    void Update()
    {
        try
        {
            if (caretFrames > 0)
                Caret();
            if (Input.GetMouseButtonDown(0))
                Press();
            if (pressName != null && Input.GetMouseButtonUp(0))         // (down and up in one frame: a quick click)
                Release();
        }
        catch (Exception e)
        {
            pressName = null;
            EndCaret();
            if (said++ < 8)
                Log?.LogWarning("chat name click: " + e.Message);
        }
    }

    // the chat's message list, kept between presses (a press anywhere asks only whether it is in this rectangle); looked up again when
    // the window was rebuilt
    static LoopListView list;
    static RectTransform listRt;

    static bool FindList()
    {
        if (listRt != null && list != null)
            return true;
        var l = Chat()?.View?.MessageListLoopListView;
        var rt = l != null ? l.transform.TryCast<RectTransform>() : null;
        if (rt == null)
            return false;
        list = l;
        listRt = rt;
        return true;
    }

    void Press()
    {
        pressName = null;
        pressText = null;
        pressRow = null;
        if (!FindList())
            return;
        if (!list.gameObject.activeInHierarchy)
        {
            list = null;                                              // a closed window, or one built anew elsewhere
            listRt = null;
            if (!FindList() || !list.gameObject.activeInHierarchy)
                return;
        }
        Camera cam = HudKit.Cam(listRt);                              // (each time: a window can move to another canvas)
        Vector3 at = Input.mousePosition;
        if (!RectTransformUtility.RectangleContainsScreenPoint(listRt, at, cam))
            return;
        presses++;
        var top = TopHit(at);
        var item = top != null ? top.transform.GetComponentInParent<LoopListViewItem>() : null;
        if (item == null || !item.transform.IsChildOf(list.transform))
            return;
        var row = item.UserObjectData?.TryCast<UIChatSystem.ChatMessageItemView>();
        var msg = row?.Message;
        if (msg == null)
            return;
        TMP_Text text = row.LeftMessage != null && row.LeftMessage.gameObject.Pointer == top.Pointer ? row.LeftMessage
            : row.RightMessage != null && row.RightMessage.gameObject.Pointer == top.Pointer ? row.RightMessage : null;
        string name = text != null ? NameAt(text, msg, at, cam) : null;
        if (name == null)
            return;
        onName++;
        pressText = text;
        pressRow = row;
        pressMessage = msg.Pointer;
        pressAt = at;
        pressName = name;
    }

    void Release()
    {
        string name = pressName;
        pressName = null;
        Vector3 at = Input.mousePosition;
        var es = EventSystem.current;
        float slop = Math.Max(5, es != null ? es.pixelDragThreshold : 10);
        if ((at - pressAt).sqrMagnitude > slop * slop)
            return;                                                   // the list was dragged
        var top = TopHit(at);
        if (top == null || pressText == null || top.Pointer != pressText.gameObject.Pointer)
            return;
        var msg = pressRow?.Message;
        if (msg == null || msg.Pointer != pressMessage)
            return;                                                   // the row shows another message now (new lines came)
        Add(name);
    }

    // the name pressed in a row's text: the pilot's name when the letter under the mouse is in "[TAG] Name" of the text's first line
    static string NameAt(TMP_Text text, ChatMessageVo msg, Vector3 at, Camera cam)
    {
        var u = msg.User;
        string name = u?.Username;
        if (string.IsNullOrEmpty(name) || u.IsSystem() || u.Usertype == "cmd" || UIChatSystem.IsSelfMessage(msg))
            return null;
        int ci = Letter(text, at, cam);
        var ti = text.textInfo;
        int count = ti != null ? ti.characterCount : 0;
        if (ci < 0 || ci >= count)
            return null;
        var chars = ti.characterInfo;
        var head = new StringBuilder();
        for (int i = 0; i < count && i < 512; i++)
        {
            char c = chars[i].character;
            if (c == '\n')
                break;
            head.Append(c);
        }
        if (ci >= head.Length)
            return null;                                              // in the message, under its first line
        return ChatNameText.NameRange(head.ToString(), name, u.IsAdministrator ? null : u.ClanTag, out int from, out int to)
            && ci >= from && ci < to ? name : null;
    }

    // the letter under the point: the one it is in, else the nearest one on that line when the point is within 3 px of it (the gaps
    // between letters)
    static int Letter(TMP_Text text, Vector3 at, Camera cam)
    {
        int ci = TMP_TextUtilities.FindIntersectingCharacter(text, at, cam, false);
        if (ci >= 0)
            return ci;
        int line = TMP_TextUtilities.FindIntersectingLine(text, at, cam);
        if (line < 0)
            return -1;
        ci = TMP_TextUtilities.FindNearestCharacterOnLine(text, at, line, cam, false);
        var ti = text.textInfo;
        if (ci < 0 || ti == null || ci >= ti.characterCount)
            return -1;
        var c = ti.characterInfo[ci];
        var t = text.transform;
        float x0 = RectTransformUtility.WorldToScreenPoint(cam, t.TransformPoint(c.bottomLeft)).x;
        float x1 = RectTransformUtility.WorldToScreenPoint(cam, t.TransformPoint(c.topRight)).x;
        return at.x >= Math.Min(x0, x1) - 3f && at.x <= Math.Max(x0, x1) + 3f ? ci : -1;
    }

    void Add(string name)
    {
        var input = Chat()?.View?.SendAreaTMPInputField;
        if (input == null)
            return;
        string was = input.text ?? "";
        int limit = input.characterLimit > 0 ? input.characterLimit : UIChatSystem.MessageCharacterLimit;
        string now = ChatNameText.Append(was, name, limit), what;
        if (now == null)
        {
            tooLong++;
            now = was;
            what = "no room left in the chat input";
        }
        else if (now == was)
        {
            already++;
            what = "already in the chat input";
        }
        else
        {
            added++;
            input.text = now;
            what = "put into the chat input";
        }
        last = name;
        if (added + already + tooLong <= 30)
            Log?.LogInfo($"chat: name '{name}' clicked: {what}");
        // the focus and the caret: the press took the focus off the input (the event system deselects on a click elsewhere); the client's
        // own focus handlers run as on a click into the input (the typing state that keeps keys off the ship)
        if (caretFrames == 0)                                         // (not again while the last click's caret job runs)
            selectAllWas = input.onFocusSelectAll;
        input.onFocusSelectAll = false;
        var es = EventSystem.current;
        if (es != null && (es.currentSelectedGameObject == null || es.currentSelectedGameObject.Pointer != input.gameObject.Pointer))
            es.SetSelectedGameObject(input.gameObject);
        input.ActivateInputField();
        input.stringPosition = now.Length;
        caretInput = input;
        caretFrames = 10;
    }

    // the frames after a click: once the input has the focus the caret goes to the end (the activation happens in the input's LateUpdate
    // and would select the whole text with onFocusSelectAll)
    void Caret()
    {
        var input = caretInput;
        if (input == null)
        {
            EndCaret();
            return;
        }
        bool focused = input.isFocused;
        if (focused)
            input.MoveTextEnd(false);
        if (focused || --caretFrames <= 0)
            EndCaret();
    }

    // the caret job ends: the input's own select-all-on-focus back
    void EndCaret()
    {
        var input = caretInput;
        caretFrames = 0;
        caretInput = null;
        try
        {
            if (input != null)
                input.onFocusSelectAll = selectAllWas;
        }
        catch (Exception)
        {
        }
    }

    // the top thing under a screen point (what a click there reaches)
    static GameObject TopHit(Vector3 at)
    {
        var es = EventSystem.current;
        if (es == null)
            return null;
        var data = new PointerEventData(es);
        data.position = new Vector2(at.x, at.y);
        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        es.RaycastAll(data, hits);
        return hits.Count > 0 ? hits[0].gameObject : null;
    }

    // the chat window (the windows live on the zone scene's UIComponent, LiveCheck.Window)
    static UIChat Chat()
    {
        var scene = Game.ZoneScene;
        var ui = scene != null ? scene.GetComponent<UIComponent>() : null;
        UIBaseWindow w = null;
        if (ui == null || ui.AllWindowsDic == null || !ui.AllWindowsDic.TryGetValue((int)WindowId.WindowIDChat, out w) || w == null)
            return null;
        return w.GetComponent<UIChat>();
    }

    // LiveCheck
    internal static string Report() =>
        $"presses on the chat list {presses}, on a name {onName}, names put into the input {added}, already there {already}, no room {tooLong}, last '{last}'";
}
