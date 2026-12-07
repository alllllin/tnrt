using System;
using System.Collections.Generic;

namespace Business.Battle.Hfsm
{
    /// <summary>
    /// A node in a hierarchical finite state machine.
    /// The machine owns activation and transition ordering; subclasses only
    /// provide initial-state and transition decisions plus lifecycle hooks.
    /// </summary>
    public abstract class HfsmState
    {
        private readonly List<HfsmState> _children = new List<HfsmState>();

        protected HfsmState(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("State name cannot be empty.", nameof(name));
            }

            Name = name;
        }

        public string Name { get; }
        public HfsmState Parent { get; private set; }
        public HfsmState ActiveChild { get; internal set; }
        public IReadOnlyList<HfsmState> Children => _children;

        protected virtual HfsmState GetInitialState()
        {
            return null;
        }

        protected virtual HfsmState GetTransition()
        {
            return null;
        }

        protected virtual void OnEnter()
        {
        }

        protected virtual void OnExit()
        {
        }

        protected virtual void OnUpdate(float deltaTime)
        {
        }

        protected internal void AddChild(HfsmState child)
        {
            if (child == null)
            {
                throw new ArgumentNullException(nameof(child));
            }

            if (child == this || child.IsAncestorOf(this))
            {
                throw new InvalidOperationException(
                    "A state cannot be attached to itself or one of its ancestors.");
            }

            if (child.Parent != null)
            {
                throw new InvalidOperationException(
                    "A state cannot be attached to more than one parent.");
            }

            child.Parent = this;
            _children.Add(child);
        }

        internal void EnterSelf()
        {
            OnEnter();
        }

        internal void ExitSelf()
        {
            OnExit();
        }

        internal void UpdateActivePath(float deltaTime)
        {
            ActiveChild?.UpdateActivePath(deltaTime);
            OnUpdate(deltaTime);
        }

        internal HfsmState GetInitialChild()
        {
            HfsmState initialState = GetInitialState();
            if (initialState == null)
            {
                return null;
            }

            if (initialState.Parent != this)
            {
                throw new InvalidOperationException(
                    $"Initial state {initialState.Name} is not a direct child of {Name}.");
            }

            return initialState;
        }

        internal HfsmState FindTransition()
        {
            HfsmState transition = GetTransition();
            if (transition != null)
            {
                if (transition.Parent != this)
                {
                    throw new InvalidOperationException(
                        $"Transition target {transition.Name} is not a direct child of {Name}.");
                }

                return transition;
            }

            return ActiveChild?.FindTransition();
        }

        internal bool IsAncestorOf(HfsmState state)
        {
            for (HfsmState current = state; current != null; current = current.Parent)
            {
                if (current == this)
                {
                    return true;
                }
            }

            return false;
        }

        public string GetPath()
        {
            Stack<string> names = new Stack<string>();
            for (HfsmState current = this; current != null; current = current.Parent)
            {
                names.Push(current.Name);
            }

            return string.Join("/", names);
        }

        public HfsmState GetActiveLeaf()
        {
            HfsmState current = this;
            while (current.ActiveChild != null)
            {
                current = current.ActiveChild;
            }

            return current;
        }

    }
}
