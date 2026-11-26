using System;

namespace Core
{
    /// <summary>
    /// Contract for an OOP state bound to a context object of type <typeparamref name="TContext"/>.
    /// </summary>
    public interface IState<in TContext>
    {
        string StateName { get; }
        void Enter(TContext context);
        void Tick(TContext context, float dt);
        void Exit(TContext context);
    }

    /// <summary>
    /// Generic finite state machine supporting clean Enter/Tick/Exit lifecycle and change notifications.
    /// </summary>
    public sealed class StateMachine<TContext>
    {
        private readonly TContext _context;

        public IState<TContext> CurrentState { get; private set; }
        public string CurrentStateName => CurrentState != null ? CurrentState.StateName : "None";

        public event Action<IState<TContext>, IState<TContext>> OnStateChanged;

        public StateMachine(TContext context)
        {
            _context = context;
        }

        public void ClearSubscribers() => OnStateChanged = null;

        public void ChangeState(IState<TContext> nextState)
        {
            if (nextState == null || ReferenceEquals(CurrentState, nextState))
            {
                return;
            }

            var previous = CurrentState;
            previous?.Exit(_context);
            CurrentState = nextState;
            CurrentState.Enter(_context);
            OnStateChanged?.Invoke(previous, CurrentState);
        }

        public void Tick(float dt)
        {
            CurrentState?.Tick(_context, dt);
        }
    }
}
