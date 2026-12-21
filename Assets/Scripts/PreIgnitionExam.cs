using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

[RequireComponent(typeof(AudioSource))]
public sealed class PreIgnitionExam : MonoBehaviour
{
    [SerializeField] private FirstPersonDriver driver;
    [SerializeField] private Transform seatBeltBuckle;
    [SerializeField] private Transform brakePedal;
    [SerializeField] private Transform clutchPedal;
    [SerializeField] private Transform dashboard;
    [SerializeField] private ManualVehicleChecks vehicleChecks;
    [SerializeField, Min(0f)] private float instructionDelay = 2f;
    [SerializeField, Range(30, 240)] private int beatsPerMinute = 90;
    [SerializeField, Range(0.03f, 0.3f)] private float hitWindowSeconds = 0.15f;
    [SerializeField, Range(0f, 1f)] private float metronomeVolume = 0.65f;
    [SerializeField] private bool useMixedPatterns;
    [SerializeField, Range(2, 5)] private int arrowSequenceLength = 3;

    private enum Step { Outside, Preparation, SeatBelt, WaitForInstruction, Clutch, Brake, StartEngine, DeviceChecks }
    private enum Pattern { Tap, ArrowSequence, Hold }

    private static readonly Key[] ArrowKeys = { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow };
    private readonly InputAction beatInput = new("Exam Beat", InputActionType.PassThrough);
    private readonly Queue<(Key key, bool isPressed, double time)> beatEvents = new();
    private readonly Pattern[] patternOrder = { Pattern.Tap, Pattern.ArrowSequence, Pattern.Hold };
    private readonly Key[] notes = new Key[5];
    private Step step;
    private float instructionTime;
    private Font promptFont;
    private GUIStyle promptStyle;
    private AudioSource metronome;
    private AudioClip metronomeClip;
    private double beatOrigin;
    private double secondsPerBeat;
    private double targetBeat;
    private double validWindow;
    private bool beatPending;
    private bool metronomeRunning;
    private bool retryPattern;
    private string beatFeedback = string.Empty;
    private double feedbackUntil;
    private int nextPattern;
    private Pattern currentPattern;
    private int noteIndex;
    private int noteCount;

    private void Awake()
    {
        metronome = GetComponent<AudioSource>();
        nextPattern = patternOrder.Length;
        beatInput.AddBinding("<Keyboard>/space");
        if (useMixedPatterns)
        {
            beatInput.AddBinding("<Keyboard>/upArrow");
            beatInput.AddBinding("<Keyboard>/downArrow");
            beatInput.AddBinding("<Keyboard>/leftArrow");
            beatInput.AddBinding("<Keyboard>/rightArrow");
        }
    }

    private void OnEnable()
    {
        beatInput.performed += RecordBeat;
        beatInput.Enable();
    }

    private void OnDisable()
    {
        beatInput.Disable();
        beatInput.performed -= RecordBeat;
        beatEvents.Clear();
        beatPending = false;
        StopMetronome();
    }

    private void OnDestroy()
    {
        beatInput.Dispose();
        if (metronomeClip != null)
            Destroy(metronomeClip);
        if (promptFont != null)
            Destroy(promptFont);
    }

    private void Update()
    {
        switch (step)
        {
            case Step.Outside when driver.IsSeated:
                ShowStep(Step.Preparation, null);
                break;
            case Step.Preparation when driver.InteractPressed:
                ShowStep(Step.SeatBelt, seatBeltBuckle);
                break;
            case Step.WaitForInstruction when Time.time >= instructionTime:
                ShowStep(Step.Clutch, clutchPedal);
                break;
        }

        if (step == Step.DeviceChecks && !vehicleChecks.IsRunning)
            StopMetronome();

        bool needsBeat = step is Step.SeatBelt or Step.Clutch or Step.Brake or Step.StartEngine ||
            (step == Step.DeviceChecks && vehicleChecks.IsAwaitingBeat);
        if (needsBeat)
            UpdateBeat();
        beatEvents.Clear();
    }

    private void RecordBeat(InputAction.CallbackContext context)
    {
        // 프레임이 늦어져도 입력 이벤트가 발생한 시각을 오디오 시간축으로 환산한다.
        if (context.control is KeyControl key)
        {
            double time = AudioSettings.dspTime + context.time - InputState.currentTime;
            beatEvents.Enqueue((key.keyCode, key.isPressed, time));
        }
    }

    private void UpdateBeat()
    {
        double now = AudioSettings.dspTime;
        if (!beatPending)
        {
            if (!metronomeRunning)
                StartMetronome(now);

            // 안내가 표시된 뒤 준비할 시간을 주고 같은 박자 간격 위에서 목표를 고른다.
            noteIndex = 0;
            if (!retryPattern)
                PreparePattern();
            retryPattern = false;
            double leadBeats = currentPattern == Pattern.Tap ? 0.5 : 1.0;
            double earliestBeat = now + secondsPerBeat * leadBeats;
            targetBeat = beatOrigin + Math.Ceiling((earliestBeat - beatOrigin) / secondsPerBeat) * secondsPerBeat;
            beatPending = true;
            return;
        }

        while (beatEvents.TryDequeue(out var input))
        {
            Key expectedKey = notes[noteIndex];
            // Key.None은 홀드 패턴의 Space 떼기 입력이다.
            bool expectsRelease = expectedKey == Key.None;
            if (!input.isPressed && (!expectsRelease || input.key != Key.Space))
                continue;

            double offset = input.time - targetBeat;
            if (offset > validWindow)
                break;

            if (offset < -validWindow)
            {
                if (!input.isPressed)
                {
                    MissBeat("Space를 너무 일찍 뗐습니다", now);
                    return;
                }

                SetFeedback("너무 빨랐습니다", now);
                continue;
            }

            if (input.isPressed && input.key != expectedKey)
            {
                MissBeat("표시된 키와 다릅니다", now);
                return;
            }

            SetFeedback(Math.Abs(offset) <= validWindow * 0.5 ? "정확" : "아슬아슬", now);
            noteIndex++;
            if (noteIndex == noteCount)
            {
                beatPending = false;
                CompleteBeat();
                return;
            }

            targetBeat += secondsPerBeat;
        }

        if (now > targetBeat + validWindow)
            MissBeat("박자를 놓쳤습니다", now);
    }

    private void MissBeat(string message, double now)
    {
        beatPending = false;
        SetFeedback(message, now);
        if (step == Step.DeviceChecks)
            vehicleChecks.SubmitBeat(false, message);
        else
            retryPattern = true;
    }

    private void PreparePattern()
    {
        noteCount = 1;
        notes[0] = Key.Space;
        currentPattern = Pattern.Tap;
        if (!useMixedPatterns)
            return;

        if (nextPattern == patternOrder.Length)
        {
            // 세 종류를 한 번씩 출제할 수 있도록 묶음 안에서 순서만 섞는다.
            for (int i = patternOrder.Length - 1; i > 0; i--)
            {
                int other = UnityEngine.Random.Range(0, i + 1);
                (patternOrder[i], patternOrder[other]) = (patternOrder[other], patternOrder[i]);
            }
            nextPattern = 0;
        }

        currentPattern = patternOrder[nextPattern++];
        switch (currentPattern)
        {
            case Pattern.ArrowSequence:
                noteCount = Mathf.Clamp(arrowSequenceLength, 2, notes.Length);
                for (int i = 0; i < noteCount; i++)
                    notes[i] = ArrowKeys[UnityEngine.Random.Range(0, ArrowKeys.Length)];
                break;
            case Pattern.Hold:
                noteCount = 2;
                notes[1] = Key.None;
                break;
        }
    }

    private void CompleteBeat()
    {
        switch (step)
        {
            case Step.SeatBelt:
                instructionTime = Time.time + instructionDelay;
                ShowStep(Step.WaitForInstruction, dashboard);
                break;
            case Step.Clutch:
                ShowStep(Step.Brake, brakePedal);
                break;
            case Step.Brake:
                ShowStep(Step.StartEngine, dashboard);
                break;
            case Step.StartEngine:
                step = Step.DeviceChecks;
                vehicleChecks.Begin();
                break;
            case Step.DeviceChecks:
                vehicleChecks.SubmitBeat(true);
                break;
        }
    }

    private void StartMetronome(double now)
    {
        int sampleRate = AudioSettings.outputSampleRate;
        int samplesPerBeat = Mathf.RoundToInt(sampleRate * 60f / Mathf.Clamp(beatsPerMinute, 30, 240));
        secondsPerBeat = samplesPerBeat / (double)sampleRate;
        validWindow = Math.Min(hitWindowSeconds, secondsPerBeat * 0.4);
        float[] samples = new float[samplesPerBeat];
        int clickSamples = Mathf.Min(samplesPerBeat, Mathf.RoundToInt(sampleRate * 0.055f));
        for (int i = 0; i < clickSamples; i++)
        {
            float envelope = 1f - i / (float)clickSamples;
            samples[i] = Mathf.Sin(2f * Mathf.PI * 880f * i / sampleRate) * envelope * envelope * 0.4f;
        }

        if (metronomeClip != null)
            Destroy(metronomeClip);
        metronomeClip = AudioClip.Create("Exam Metronome", samplesPerBeat, 1, sampleRate, false);
        metronomeClip.SetData(samples, 0);
        metronome.clip = metronomeClip;
        metronome.loop = true;
        metronome.volume = metronomeVolume;
        beatOrigin = now + 0.25;
        metronome.PlayScheduled(beatOrigin);
        metronomeRunning = true;
    }

    private void StopMetronome()
    {
        if (!metronomeRunning)
            return;

        metronome.Stop();
        metronomeRunning = false;
    }

    private void SetFeedback(string message, double now)
    {
        beatFeedback = message;
        feedbackUntil = now + 0.5;
    }

    private void ShowStep(Step next, Transform focus)
    {
        step = next;
        driver.LookAtExamTarget(focus);
    }

    private void OnGUI()
    {
        if (promptStyle == null)
        {
            // 개발 환경에 설치된 한글 글꼴을 사용한다.
            promptFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 20);
            promptStyle = new GUIStyle(GUI.skin.box)
            {
                font = promptFont,
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
        }

        string prompt = step switch
        {
            Step.Outside when driver.CanEnter => "E / 패드 Y · 운전석에 탑승",
            Step.Outside => "WASD / 왼쪽 스틱 · 운전석 옆으로 이동\nGame 화면 클릭 후 마우스 / 오른쪽 스틱 · 시야 이동",
            Step.Preparation => "좌석과 거울 위치를 확인하세요\nE / 패드 Y · 안전띠 착용 단계로 이동",
            Step.SeatBelt => "안전띠를 매세요",
            Step.WaitForInstruction => "안전띠 착용 완료 · 시동 안내 대기",
            Step.Clutch => "클러치를 밟으세요",
            Step.Brake => "브레이크를 밟으세요",
            Step.StartEngine => "기어 중립 · 시동을 거세요",
            Step.DeviceChecks => vehicleChecks.Prompt,
            _ => string.Empty
        };

        float width = Mathf.Min(660f, Screen.width - 24f);
        float left = (Screen.width - width) / 2f;
        double now = AudioSettings.dspTime;
        if (beatPending)
        {
            string status = now < feedbackUntil ? $" · {beatFeedback}" : string.Empty;
            GUI.Box(new Rect(left, Screen.height - 118f, width, 72f),
                $"{prompt}\n{PatternInstruction()}{status}", promptStyle);
            DrawBeat(LerpMarker(now), left, width);
        }
        else
        {
            string status = now < feedbackUntil && step != Step.DeviceChecks ? $"\n{beatFeedback}" : string.Empty;
            GUI.Box(new Rect(left, Screen.height - 98f, width, 72f), prompt + status, promptStyle);
        }
    }

    private string PatternInstruction()
    {
        if (currentPattern == Pattern.Hold)
            return noteIndex == 0 ? "SPACE · 이번 박자에 누르고 유지" : "SPACE · 이번 박자에 떼기";

        if (currentPattern == Pattern.ArrowSequence)
        {
            string sequence = string.Empty;
            for (int i = 0; i < noteCount; i++)
            {
                string arrow = notes[i] switch
                {
                    Key.UpArrow => "↑",
                    Key.DownArrow => "↓",
                    Key.LeftArrow => "←",
                    _ => "→"
                };
                sequence += i == noteIndex ? $" [{arrow}]" : $" {arrow}";
            }
            return $"방향키{sequence} · {noteIndex + 1}/{noteCount}";
        }

        return "SPACE · 표시가 가운데에 오면 누르세요";
    }

    private float LerpMarker(double now)
    {
        return Mathf.Clamp01(0.5f + (float)((now - targetBeat) / (secondsPerBeat * 2)));
    }

    private void DrawBeat(float marker, float left, float width)
    {
        float top = Screen.height - 42f;
        float halfWindow = (float)(validWindow / (secondsPerBeat * 2)) * width;
        Color previousColor = GUI.color;
        GUI.color = new Color(0.13f, 0.17f, 0.20f);
        GUI.DrawTexture(new Rect(left, top, width, 12f), Texture2D.whiteTexture);
        GUI.color = new Color(0.34f, 0.74f, 0.52f);
        GUI.DrawTexture(new Rect(left + width * 0.5f - halfWindow, top, halfWindow * 2, 12f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(left + width * marker - 2f, top - 3f, 4f, 18f), Texture2D.whiteTexture);
        GUI.color = previousColor;
    }
}
