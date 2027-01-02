namespace AppHiLite;

/// <summary>One hover delay and grace period for both the icon and the windows.</summary>
public sealed class HoverTiming
{
    public const double DelaySeconds = 0.5;
    public const double GraceSeconds = 1.0;

    private enum State { Idle, Waiting, Active, Away }

    private State state = State.Idle;
    private double deadline;

    public void Enter(double now)
    {
        switch (state)
        {
            case State.Active:
                break;
            case State.Away when now < deadline:
                state = State.Active;
                break;
            default:
                state = State.Waiting;
                deadline = now + DelaySeconds;
                break;
        }
    }

    public void Leave(double now)
    {
        switch (state)
        {
            case State.Active:
                state = State.Away;
                deadline = now + GraceSeconds;
                break;
            case State.Waiting:
                state = State.Idle;
                break;
        }
    }

    public bool ShouldHighlight(double now)
    {
        if (state == State.Waiting && now >= deadline) state = State.Active;
        return state == State.Active;
    }

    public bool IsWaiting => state == State.Waiting;
    public double WaitingDeadline => deadline;
}
