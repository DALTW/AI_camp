using UnityEngine;

public sealed class ManualVehicleChecks : MonoBehaviour
{
    [SerializeField] private FirstPersonDriver driver;
    [SerializeField] private Transform dashboard;
    [SerializeField] private Transform gearLever;
    [SerializeField] private Transform lightSwitch;
    [SerializeField] private Transform turnSignalLever;
    [SerializeField] private Transform wiperSwitch;
    [SerializeField] private Transform wiperPivot;
    [SerializeField] private Light[] headlamps;
    [SerializeField] private Light leftIndicator;
    [SerializeField] private Light rightIndicator;
    [SerializeField, Min(0.1f)] private float feedbackDuration = 1.3f;
    [SerializeField, Min(0f)] private float lowBeamIntensity = 1.5f;
    [SerializeField, Min(0f)] private float highBeamIntensity = 4f;

    private enum Command
    {
        SecondGear, ReverseGear, Neutral,
        LowBeam, HighBeam, LightsOff,
        SignalLeft, SignalRight, SignalOff,
        WipersOn, WipersOff
    }

    private const int DeductionPerCheck = 5;
    private Command[][] checks;
    private int checkIndex;
    private int commandIndex;
    private int deduction;
    private int signalDirection;
    private bool wipersOn;
    private bool running;
    private bool showingFeedback;
    private float deadline;

    public bool IsRunning => running;
    public bool IsAwaitingBeat => running && !showingFeedback;
    public string Prompt { get; private set; } = string.Empty;

    public void Begin()
    {
        Command gear = Random.Range(0, 2) == 0 ? Command.SecondGear : Command.ReverseGear;
        Command signal = Random.Range(0, 2) == 0 ? Command.SignalLeft : Command.SignalRight;
        checks = new[]
        {
            new[] { gear, Command.Neutral },
            new[] { Command.LowBeam, Command.HighBeam, Command.LightsOff },
            new[] { signal, Command.SignalOff },
            new[] { Command.WipersOn, Command.WipersOff }
        };

        checkIndex = 0;
        commandIndex = 0;
        deduction = 0;
        running = true;
        showingFeedback = false;
        ShowInstruction();
    }

    private void Update()
    {
        if (!running)
            return;

        UpdateMovingParts();
        if (showingFeedback && Time.time >= deadline)
            AdvanceCheck();
    }

    public void SubmitBeat(bool hit, string failureMessage = "박자를 놓쳤습니다")
    {
        if (!IsAwaitingBeat)
            return;

        if (!hit)
        {
            FinishCheck(failureMessage, true);
            return;
        }

        ApplyCommand(checks[checkIndex][commandIndex]);
        commandIndex++;
        if (commandIndex == checks[checkIndex].Length)
            FinishCheck("점검 통과", false);
        else
            ShowInstruction();
    }

    private void ShowInstruction()
    {
        Command command = checks[checkIndex][commandIndex];
        Transform focus = command switch
        {
            Command.SecondGear or Command.ReverseGear or Command.Neutral => gearLever,
            Command.LowBeam or Command.HighBeam or Command.LightsOff => lightSwitch,
            Command.SignalLeft or Command.SignalRight or Command.SignalOff => turnSignalLever,
            _ => wiperSwitch
        };
        driver.LookAtExamTarget(focus);
        Prompt = $"{checkIndex + 1}/{checks.Length} · {GetInstruction(command)}";
    }

    private void FinishCheck(string message, bool failed)
    {
        if (failed)
            deduction += DeductionPerCheck;
        Prompt = failed ? $"{message} · {DeductionPerCheck}점 감점" : message;
        showingFeedback = true;
        deadline = Time.time + feedbackDuration;
    }

    private void AdvanceCheck()
    {
        ApplyCommand(Command.Neutral);
        ApplyCommand(Command.LightsOff);
        ApplyCommand(Command.SignalOff);
        ApplyCommand(Command.WipersOff);
        checkIndex++;
        if (checkIndex == checks.Length)
        {
            running = false;
            driver.LookAtExamTarget(dashboard);
            Prompt = $"운전장치 점검 종료 · {deduction}점 감점\n차량은 정차 중입니다";
            return;
        }

        showingFeedback = false;
        commandIndex = 0;
        ShowInstruction();
    }

    private void ApplyCommand(Command command)
    {
        switch (command)
        {
            case Command.SecondGear:
            case Command.ReverseGear:
            case Command.Neutral:
                float gearAngle = command == Command.SecondGear ? -22f : command == Command.ReverseGear ? 22f : 0f;
                gearLever.localRotation = Quaternion.Euler(gearAngle, 0f, 0f);
                break;
            case Command.LowBeam:
            case Command.HighBeam:
            case Command.LightsOff:
                float intensity = command == Command.LowBeam ? lowBeamIntensity :
                    command == Command.HighBeam ? highBeamIntensity : 0f;
                foreach (Light headlamp in headlamps)
                {
                    headlamp.intensity = intensity;
                    headlamp.enabled = command != Command.LightsOff;
                }
                lightSwitch.localRotation = Quaternion.Euler(0f, 0f,
                    command == Command.LowBeam ? 15f : command == Command.HighBeam ? 30f : 0f);
                break;
            case Command.SignalLeft:
            case Command.SignalRight:
            case Command.SignalOff:
                signalDirection = command == Command.SignalLeft ? -1 : command == Command.SignalRight ? 1 : 0;
                turnSignalLever.localRotation = Quaternion.Euler(0f, 0f, signalDirection * 22f);
                UpdateMovingParts();
                break;
            case Command.WipersOn:
            case Command.WipersOff:
                wipersOn = command == Command.WipersOn;
                wiperSwitch.localRotation = Quaternion.Euler(0f, 0f, wipersOn ? -22f : 0f);
                UpdateMovingParts();
                break;
        }
    }

    private void UpdateMovingParts()
    {
        bool blink = Mathf.Repeat(Time.time, 1f) < 0.5f;
        leftIndicator.enabled = signalDirection < 0 && blink;
        rightIndicator.enabled = signalDirection > 0 && blink;
        float sweep = wipersOn ? Mathf.PingPong(Time.time * 100f, 65f) : 0f;
        wiperPivot.localRotation = Quaternion.Euler(0f, 0f, sweep);
    }

    private static string GetInstruction(Command command) => command switch
    {
        Command.SecondGear => "클러치를 밟고 2단으로 변속하세요",
        Command.ReverseGear => "클러치를 밟고 후진으로 변속하세요",
        Command.Neutral => "클러치를 밟고 중립으로 복귀하세요",
        Command.LowBeam => "하향등을 켜세요",
        Command.HighBeam => "상향등을 켜세요",
        Command.LightsOff => "전조등을 끄세요",
        Command.SignalLeft => "왼쪽 방향지시등을 켜세요",
        Command.SignalRight => "오른쪽 방향지시등을 켜세요",
        Command.SignalOff => "방향지시등을 끄세요",
        Command.WipersOn => "와이퍼를 켜세요",
        Command.WipersOff => "와이퍼를 끄세요",
        _ => string.Empty
    };
}
