using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace BrickPanic
{
    /// <summary>Lets the player steer a turret (Wong, 2026-11-25). During a disaster, click any turret (no person needed):
    /// the camera moves behind it, the mouse aims, the left button shoots, the right button or Esc leaves.
    /// While the player steers, the turret does not aim by itself. The game does not pause. Created by the first turret.</summary>
    [DefaultExecutionOrder(-10)]   // after BPJuice removes the shake, before it adds the new shake
    public class TurretControl : MonoBehaviour
    {
        [Tooltip("Mouse sensitivity in degrees per pixel. Default 0.12.")]
        public float sensitivity = 0.12f;
        [Tooltip("Camera distance (m) behind the turret head. Default 5.5.")]
        public float camDistance = 5.5f;
        [Tooltip("Camera height (m) above the turret head, so the turret sits low in the view. Default 2.4.")]
        public float camHeight = 2.4f;

        public static Turret Active { get; private set; }
        static TurretControl inst;
        FlyCamera fly;
        Vector3 savedPos; Quaternion savedRot;

        public static void Ensure()
        {
            if (inst == null) inst = new GameObject("TurretControl").AddComponent<TurretControl>();
        }

        static bool DisasterRunning
        {
            get
            {
                var map = SafetyMap.Instance;
                if (map != null && map.Current != SafetyMap.Mode.None) return true;
                return DisasterState.Intensity > 0f;
            }
        }

        void Update()
        {
            var mouse = Mouse.current; var kb = Keyboard.current;
            var cam = Camera.main;
            if (mouse == null || cam == null) return;

            if (Active == null)
            {
                if (!DisasterRunning || !mouse.leftButton.wasPressedThisFrame) return;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                if (!Physics.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out var hit, 200f, BrickGrid.QueryMask, QueryTriggerInteraction.Ignore)) return;
                var t = hit.collider.GetComponentInParent<Turret>();
                if (t != null && t.Block != null) Enter(t, cam);   // the player can steer any turret, with or without a person inside
                return;
            }

            if (!DisasterRunning || mouse.rightButton.wasPressedThisFrame || (kb != null && kb.escapeKey.wasPressedThisFrame)) { Release(); return; }
            Vector2 d = mouse.delta.ReadValue();
            Active.ManualYaw += d.x * sensitivity;
            Active.ManualPitch = Mathf.Clamp(Active.ManualPitch + d.y * sensitivity, -15f, 85f);
            if (mouse.leftButton.isPressed && Active.TryShoot()) punch = 1f;

            // camera behind and above the turret, looking at a point far along the aim: the crosshair shows where shots go
            Vector3 aimDir = Quaternion.Euler(-Active.ManualPitch, Active.ManualYaw, 0f) * Vector3.forward;
            Vector3 flat = Quaternion.Euler(0f, Active.ManualYaw, 0f) * Vector3.forward;
            Vector3 head = Active.HeadPosition;
            Vector3 camPos = head - flat * camDistance + Vector3.up * camHeight;
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(head + aimDir * 40f - camPos));
        }

        void Enter(Turret t, Camera cam)
        {
            Active = t;
            t.PlayerControlled = true;
            t.ManualYaw = t.Yaw; t.ManualPitch = t.Pitch;
            fly = cam.GetComponent<FlyCamera>();
            savedPos = cam.transform.position; savedRot = cam.transform.rotation;
            if (fly != null) fly.enabled = false;
            Cursor.lockState = CursorLockMode.Locked;
            ShowHud(true);
        }

        /// <summary>Leaves the turret: the camera goes back where it was.</summary>
        public static void Release()
        {
            if (Active != null) Active.PlayerControlled = false;
            Active = null;
            if (inst == null) return;
            var cam = Camera.main;
            if (cam != null && inst.fly != null)
            {
                cam.transform.SetPositionAndRotation(inst.savedPos, inst.savedRot);
                inst.fly.enabled = true;   // FlyCamera reads its yaw and pitch again in OnEnable
            }
            inst.fly = null;
            Cursor.lockState = CursorLockMode.None;
            inst.ShowHud(false);
        }

        // ---------------- HUD in the game's own style (Wong, 2026-11-25) ----------------
        // The heat bar is a copy of the HUD's WEAR pill (same panel, font and fill), so it matches the rest of the game.

        RectTransform hudRoot, pill, fill;
        Image fillImg;
        TextMeshProUGUI label, hint;
        Image[] pillIcons;
        readonly RectTransform[] cross = new RectTransform[4];
        float punch;
        BPTheme theme;

        void BuildHud()
        {
            if (hudRoot != null) return;
            var hud = FindFirstObjectByType<BrickPanicHud>();
            if (hud == null || hud.wearPill == null) return;
            theme = hud.theme;
            var canvas = hud.wearPill.GetComponentInParent<Canvas>().rootCanvas;
            hudRoot = new GameObject("TurretHud", typeof(RectTransform)).GetComponent<RectTransform>();
            hudRoot.SetParent(canvas.transform, false);
            hudRoot.anchorMin = Vector2.zero; hudRoot.anchorMax = Vector2.one; hudRoot.offsetMin = hudRoot.offsetMax = Vector2.zero;

            // heat pill: a copy of the WEAR pill
            pill = Instantiate(hud.wearPill.gameObject, hudRoot).GetComponent<RectTransform>();
            pill.name = "HeatPill";
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0f);
            pill.pivot = new Vector2(0.5f, 0f);
            pill.anchoredPosition = new Vector2(0f, 120f);
            pill.localScale = Vector3.one * 1.35f;
            foreach (var b in pill.GetComponentsInChildren<Button>(true)) Destroy(b);
            label = pill.GetComponentInChildren<TextMeshProUGUI>(true);
            if (hud.wearFill != null) fill = pill.Find(PathFrom(hud.wearPill, hud.wearFill)) as RectTransform;
            if (fill != null) fillImg = fill.GetComponent<Image>();
            var icons = new System.Collections.Generic.List<Image>();
            foreach (var img in pill.GetComponentsInChildren<Image>(true)) if (theme != null && img.sprite == theme.wear) icons.Add(img);
            pillIcons = icons.ToArray();

            // controls hint in the HUD font
            hint = new GameObject("Hint", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            hint.rectTransform.SetParent(hudRoot, false);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            hint.rectTransform.sizeDelta = new Vector2(900f, 40f);
            if (theme != null) { hint.font = theme.number; if (theme.numberOutline != null) hint.fontSharedMaterial = theme.numberOutline; hint.color = theme.cream; }
            hint.fontSize = 26f;
            hint.alignment = TextAlignmentOptions.Center;
            hint.text = "LEFT CLICK  SHOOT      RIGHT CLICK / ESC  LEAVE";
            hint.raycastTarget = false;

            // crosshair: four chunky bars with a dark edge (like the HUD's outlined text)
            for (int i = 0; i < 4; i++)
            {
                var edge = new GameObject("Cross", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                edge.SetParent(hudRoot, false);
                edge.anchorMin = edge.anchorMax = new Vector2(0.5f, 0.5f);
                bool vertical = i >= 2;
                edge.sizeDelta = vertical ? new Vector2(18f, 40f) : new Vector2(40f, 18f);
                var ei = edge.GetComponent<Image>();
                ei.sprite = null; ei.raycastTarget = false;   // plain bars: a sliced pill this small turns into a diamond
                ei.color = theme != null ? theme.ink : Color.black;
                var core = new GameObject("Core", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                core.SetParent(edge, false);
                core.anchorMin = Vector2.zero; core.anchorMax = Vector2.one; core.offsetMin = new Vector2(4f, 4f); core.offsetMax = new Vector2(-4f, -4f);
                var ci = core.GetComponent<Image>();
                ci.sprite = null; ci.raycastTarget = false;
                ci.color = theme != null ? theme.cream : Color.white;
                cross[i] = edge;
            }
            hudRoot.gameObject.SetActive(false);
        }

        static string PathFrom(Transform root, Transform t)
        {
            string path = t.name;
            while (t.parent != null && t.parent != root) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }

        void ShowHud(bool on)
        {
            if (on) BuildHud();
            if (hudRoot != null) hudRoot.gameObject.SetActive(on);
            if (on && Active != null && pillIcons != null && Active.Def != null && Active.Def.icon != null)
                foreach (var i in pillIcons) i.sprite = Active.Def.icon;
        }

        void LateUpdate()
        {
            if (Active == null || hudRoot == null || !hudRoot.gameObject.activeSelf) return;
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 6f);
            float heat = Active.Heat;
            if (fill != null) fill.anchorMax = new Vector2(Mathf.Max(0.04f, heat), 1f);
            if (fillImg != null && theme != null) fillImg.color = Active.Overheated ? theme.red : Color.Lerp(Active.IsWater ? theme.blue : theme.green, theme.orange, heat);
            if (label != null)
            {
                string gun = Active.IsWater ? "WATER GUN" : "CANNON";
                label.text = Active.RoofBlocked ? "ROOF BLOCKS THE SHOT" : Active.Overheated ? "OVERHEATED!" : $"{gun}  HEAT {heat * 100f:0}%";
                if (theme != null) label.color = Active.RoofBlocked || Active.Overheated ? theme.red : theme.cream;
            }
            pill.localScale = Vector3.one * 1.35f * (1f + 0.06f * punch) + (Active.Overheated ? (Vector3)Random.insideUnitCircle * 0.02f : Vector3.zero);
            float gap = 30f + 16f * punch;
            cross[0].anchoredPosition = new Vector2(-gap, 0f); cross[1].anchoredPosition = new Vector2(gap, 0f);
            cross[2].anchoredPosition = new Vector2(0f, gap); cross[3].anchoredPosition = new Vector2(0f, -gap);
        }
    }
}
