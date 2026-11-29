using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace OopsAllMonkeys.Adaptive
{
    public enum PuzzleAction { Open, Close, Turn, Reject, Accept, Restart }

    public sealed class CalibrationTerminal : MonoBehaviour
    {
        [SerializeField, Tooltip("Lighting circuit restored by this terminal.")] private LightingCircuit circuit;
        [SerializeField, Tooltip("Screen with the calibration layout.")] private UIDocument document;
        [SerializeField, Tooltip("Operator camera framed on the physical display during calibration.")] private Camera operatorCamera;
        [SerializeField, Tooltip("Viewing pose in front of the instrument.")] private Transform viewingPose;
        [SerializeField, Tooltip("Depth of field volume for this instrument.")] private GameObject focusVolume;
        [SerializeField, Tooltip("Backlight on the glass. Brightness is set on its material.")] private MeshRenderer displayBacklight;
        [SerializeField, Min(.01f), Tooltip("Seconds to lean towards the screen.")] private float focusTime = .25f;
        private Vector3 savedPosition, approachPosition;
        private Quaternion savedRotation, approachRotation;
        private float approachStarted;
        [SerializeField, Tooltip("Faceplate provided with the four image fragments.")] private Texture2D faceplate;
        [SerializeField, Tooltip("Upright quadrants in reading order.")] private Texture2D[] quadrants;
        [SerializeField, Tooltip("Starting clockwise quarter-turns in reading order.")] private int[] initial = { 1, 3, 2, 1 };
        [SerializeField, Min(1), Tooltip("Rejected submissions before a general hint.")] private int firstHint = 2;
        [SerializeField, Min(2), Tooltip("Rejected submissions before naming a sector.")] private int preciseHint = 4;
        [SerializeField, Tooltip("Local controls and reticle to suspend during interaction.")] private Behaviour[] suspend;
        private readonly Button[] tiles = new Button[RotationPuzzle.Sectors];
        private readonly Action[] clicks = new Action[RotationPuzzle.Sectors];
        private bool[] previouslyEnabled;
        private VisualElement screen;
        private Button submit, close;
        private Label response, progress;
        private PuzzleAction lastAction;
        private bool approaching;
        private CursorLockMode previousLock;
        private bool previousCursor;
        public RotationPuzzle Puzzle { get; } = new RotationPuzzle();
        [SerializeField, Min(.1f), Tooltip("Idle time after a move before offering help.")] private float idle = 8;
        [SerializeField, Min(.1f), Tooltip("Duration of a successful turn cue.")] private float confirmation = 1.8f;
        [SerializeField, Min(.05f), Tooltip("Time between hint checks while active.")] private float interval = .2f;
        [SerializeField, Tooltip("Physical screen quadrants in reading order.")] private Transform[] worldTiles;
        private readonly AssistanceRule assistance = new AssistanceRule();
        private double nextReview;
        private HelpKind shownHelp;
        private int lastTurned;
        public HelpKind Help => shownHelp;
        public bool IsOpen { get; private set; }
        public int HintLevel => Puzzle.HintLevel(firstHint, preciseHint);
        private static readonly string[] SectorHints = {
            "Поверните верхнюю левую плитку.", "Поверните верхнюю правую плитку.",
            "Поверните нижнюю левую плитку.", "Поверните нижнюю правую плитку." };
        private static readonly string[] ProgressLabels = { "На месте: 0 из 4", "На месте: 1 из 4", "На месте: 2 из 4", "На месте: 3 из 4", "На месте: 4 из 4" };
        private static readonly string[] TileNames = { "a","b","c","d" };

        private void OnValidate() => preciseHint = Mathf.Max(firstHint + 1, preciseHint);
        private void Awake()
        {
            if (!circuit || !document || !operatorCamera || !viewingPose || initial == null || initial.Length != tiles.Length ||
                quadrants == null || quadrants.Length != tiles.Length || Array.Exists(quadrants, t => !t))
            {
                Debug.LogError("CalibrationTerminal requires a panel, screen and four ordered image fragments/rotations.", this);
                enabled = false;
                return;
            }
            previouslyEnabled = new bool[suspend?.Length ?? 0];
            Puzzle.Reset(initial);
            DrawWorld();
        }
        private void OnEnable() { if (circuit) circuit.Tripped += ResetBoard; }
        private void ResetBoard()
        {
            Puzzle.Reset(initial);
            DrawWorld();
        }
        private void OnDisable()
        {
            if (circuit) circuit.Tripped -= ResetBoard;
            Close();
            if (submit != null) submit.clicked -= Submit;
            if (close != null) close.clicked -= Close;
            for (int i = 0; i < tiles.Length; i++) if (tiles[i] != null) tiles[i].clicked -= clicks[i];
            screen = null;
        }

        private bool Bind()
        {
            var root = document.rootVisualElement;
            screen = root?.Q("terminal");
            submit = screen?.Q<Button>("submit");
            close = screen?.Q<Button>("close");
            response = screen?.Q<Label>("response");
            progress = screen?.Q<Label>("progress");
            var frame = screen?.Q("frame");
            if (submit == null || close == null || response == null || progress == null || frame == null) return false;
            if (faceplate) frame.style.backgroundImage = new StyleBackground(faceplate);
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i] = screen.Q<Button>(TileNames[i]);
                if (tile == null) return false;
                int index = i;
                clicks[i] = () => Rotate(index);
                tile.clicked += clicks[i];
                tile.style.width = tile.style.height = Length.Percent(50);
                tile.style.marginLeft = tile.style.marginRight = tile.style.marginTop = tile.style.marginBottom = 0;
                tile.style.backgroundImage = new StyleBackground(quadrants[i]);
            }
            submit.clicked += Submit;
            close.clicked += Close;
            return true;
        }
        public void Open()
        {
            if (!isActiveAndEnabled || IsOpen || !circuit.NeedsRepair) return;
            if (Puzzle.Solved) Puzzle.Reset(initial);
            if (screen == null && !Bind())
            {
                Debug.LogError("Calibration layout is missing a terminal control.", this);
                enabled = false;
                return;
            }
            previousLock = Cursor.lockState;
            previousCursor = Cursor.visible;
            circuit.Inspect();
            var view = operatorCamera.transform;
            savedPosition = view.localPosition;
            savedRotation = view.localRotation;
            approachPosition = view.position;
            approachRotation = view.rotation;
            approachStarted = Time.unscaledTime;
            if (focusVolume) focusVolume.SetActive(true);
            if (displayBacklight) displayBacklight.enabled = true;
            for (int i = 0; i < previouslyEnabled.Length; i++)
            {
                if (!suspend[i]) continue;
                if (suspend[i] is IPanelInputLock input)
                {
                    previouslyEnabled[i] = !input.InputLocked;
                    input.InputLocked = true;
                }
                else
                {
                    previouslyEnabled[i] = suspend[i].enabled;
                    suspend[i].enabled = false;
                }
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            IsOpen = true;
            screen.style.display = DisplayStyle.Flex;
            approaching = true;
            screen.style.opacity = 0;
            Draw();
            tiles[0].Focus();
            Observe(PuzzleAction.Open);
        }
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            shownHelp = HelpKind.None;
            screen.style.display = DisplayStyle.None;
            if (focusVolume) focusVolume.SetActive(false);
            if (displayBacklight) displayBacklight.enabled = false;
            operatorCamera.transform.SetLocalPositionAndRotation(savedPosition, savedRotation);
            for (int i = 0; i < previouslyEnabled.Length; i++)
            {
                if (!suspend[i]) continue;
                if (suspend[i] is IPanelInputLock input) input.InputLocked = !previouslyEnabled[i];
                else suspend[i].enabled = previouslyEnabled[i];
            }
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
            Observe(PuzzleAction.Close);
        }
        private void LateUpdate()
        {
            if (!IsOpen) return;
            float blend = Mathf.SmoothStep(0, 1, (Time.unscaledTime - approachStarted) / focusTime);
            if (approaching)
            {
                screen.style.opacity = blend;
                approaching = blend < 1;
            }
            operatorCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(approachPosition, viewingPose.position, blend),
                Quaternion.Slerp(approachRotation, viewingPose.rotation, blend));
        }
        private void Update()
        {
            if (!IsOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            else if (Time.timeAsDouble >= nextReview)
            {
                nextReview = Time.timeAsDouble + interval;
                var kind = assistance.Choose(Time.timeAsDouble, idle, preciseHint, firstHint);
                if (kind != shownHelp) ShowHelp(kind);
            }
        }
        public void Rotate(int index)
        {
            if (!IsOpen || Puzzle.Solved || index < 0 || index >= tiles.Length) return;
            lastTurned = index;
            Puzzle.Rotate(index);
            Draw();
            if (Puzzle.Correct == RotationPuzzle.Sectors) Submit();
            else Observe(PuzzleAction.Turn);
        }
        public void Submit()
        {
            if (!IsOpen) return;
            if (!Puzzle.Submit())
            {
                Observe(PuzzleAction.Reject);
                return;
            }
            circuit.Repair();
            Close();
        }

        private void Observe(PuzzleAction action)
        {
            lastAction = action;
            assistance.Observe(action, Puzzle.Correct, Puzzle.Errors, Time.timeAsDouble, confirmation);
            nextReview = Time.timeAsDouble + interval;
            if (IsOpen) ShowHelp(assistance.Choose(Time.timeAsDouble, idle, preciseHint, firstHint));
        }

        private void ShowHelp(HelpKind kind)
        {
            shownHelp = kind;
            response.text = kind switch {
                HelpKind.Point => SectorHints[Puzzle.FirstWrong],
                HelpKind.Hint => Puzzle.Correct == RotationPuzzle.Sectors - 1
                    ? "Осталась одна плитка. Где рисунок не сходится?"
                    : "Надпись должна оказаться внизу.",
                HelpKind.Confirm => "Эта плитка на месте.",
                _ => lastAction == PuzzleAction.Reject ? "Рисунок пока не сходится." : "Поверните плитки, чтобы вернуть свет." };
            for (int i = 0; i < tiles.Length; i++)
            {
                var style = tiles[i].style;
                bool pointed = kind == HelpKind.Point && i == Puzzle.FirstWrong;
                bool confirmed = kind == HelpKind.Confirm && i == lastTurned;
                StyleColor color = new StyleColor(StyleKeyword.Null);
                if (pointed) color = new Color(1,.7f,.2f);
                if (confirmed) color = new Color(.48f,1,.76f);
                style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = color;
                StyleFloat width = pointed || confirmed ? new StyleFloat(4) : new StyleFloat(StyleKeyword.Null);
                style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = width;
            }
        }
        private void DrawWorld()
        {
            if (worldTiles == null) return;
            for (int i = 0; i < Mathf.Min(tiles.Length, worldTiles.Length); i++)
                if (worldTiles[i]) worldTiles[i].localRotation = Quaternion.Euler(0, 0, -90 * Puzzle.Turns(i));
        }
#if UNITY_EDITOR
        [SerializeField, Tooltip("Show calibration progress and assistance state in Scene view.")] private bool diagnostics;
        private void OnDrawGizmosSelected()
        {
            if (diagnostics && Application.isPlaying)
                UnityEditor.Handles.Label(transform.position, $"Сектора {Puzzle.Correct}/{RotationPuzzle.Sectors} · ошибки {Puzzle.Errors} · помощь {Help}");
        }
#endif
        private void Draw()
        {
            DrawWorld();
            progress.text = ProgressLabels[Puzzle.Correct];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i].style.rotate = new Rotate(new Angle(Puzzle.Turns(i) * 90, AngleUnit.Degree));
        }
    }
}
