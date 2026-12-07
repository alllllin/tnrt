using System;
using System.Collections.Generic;

namespace Business.Battle.Hfsm
{
    /// <summary>
    /// Drives one state tree and performs hierarchical transitions through the
    /// lowest common ancestor. Exit order is leaf-to-root; enter order is
    /// root-to-leaf.
    /// </summary>
    public sealed class HfsmStateMachine
    {
        private const int MaxReconcileTransitions = 32;
        private bool _started;
        private HfsmState _requestedTransition;

        public HfsmStateMachine(HfsmState root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
        }

        public HfsmState Root { get; }
        public bool IsStarted => _started;
        public HfsmState ActiveLeaf => _started ? Root.GetActiveLeaf() : null;
        public string ActivePath => ActiveLeaf?.GetPath() ?? string.Empty;

        public void Start()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            Root.EnterSelf();
            EnterInitialPath(Root);
        }

        public void StartAt(HfsmState target)
        {
            if (_started)
            {
                return;
            }

            if (target == null || !Root.IsAncestorOf(target))
            {
                throw new InvalidOperationException(
                    "The initial state must belong to this state tree.");
            }

            _started = true;
            Root.EnterSelf();
            EnterFromAncestor(target, Root);
            EnterInitialPath(target);
        }

        public void Reconcile()
        {
            if (!_started)
            {
                Start();
            }

            for (int i = 0; i < MaxReconcileTransitions; i++)
            {
                HfsmState transition = ConsumeRequestedTransition()
                    ?? Root.FindTransition();
                if (transition == null || transition == ActiveLeaf)
                {
                    return;
                }

                TransitionTo(transition);
            }

            throw new InvalidOperationException(
                "HFSM reconciliation exceeded the transition safety limit.");
        }

        public void RequestTransition(HfsmState target)
        {
            if (target == null || !Root.IsAncestorOf(target))
            {
                throw new InvalidOperationException(
                    "A transition target must belong to this state tree.");
            }

            _requestedTransition = target;
        }

        public void Tick(float deltaTime)
        {
            if (!_started)
            {
                Start();
            }

            if (deltaTime <= 0f)
            {
                return;
            }

            Root.UpdateActivePath(deltaTime);
            Reconcile();
        }

        public void TransitionTo(HfsmState target)
        {
            if (!_started)
            {
                Start();
            }

            if (target == null || target == ActiveLeaf)
            {
                return;
            }

            if (!Root.IsAncestorOf(target))
            {
                throw new InvalidOperationException(
                    "A transition target must belong to this state tree.");
            }

            HfsmState current = ActiveLeaf;
            HfsmState commonAncestor = FindLowestCommonAncestor(current, target);

            ExitToAncestor(current, commonAncestor);
            EnterFromAncestor(target, commonAncestor);
            EnterInitialPath(target);
        }

        public static HfsmState FindLowestCommonAncestor(
            HfsmState first,
            HfsmState second)
        {
            if (first == null || second == null)
            {
                return null;
            }

            HashSet<HfsmState> ancestors = new HashSet<HfsmState>();
            for (HfsmState current = first; current != null; current = current.Parent)
            {
                ancestors.Add(current);
            }

            for (HfsmState current = second; current != null; current = current.Parent)
            {
                if (ancestors.Contains(current))
                {
                    return current;
                }
            }

            return null;
        }

        private static void ExitToAncestor(
            HfsmState current,
            HfsmState ancestor)
        {
            while (current != null && current != ancestor)
            {
                HfsmState parent = current.Parent;
                current.ExitSelf();
                if (parent != null)
                {
                    parent.ActiveChild = null;
                }

                current = parent;
            }
        }

        private static void EnterFromAncestor(
            HfsmState target,
            HfsmState ancestor)
        {
            List<HfsmState> path = new List<HfsmState>();
            for (HfsmState current = target;
                 current != null && current != ancestor;
                 current = current.Parent)
            {
                path.Add(current);
            }

            for (int i = path.Count - 1; i >= 0; i--)
            {
                HfsmState state = path[i];
                if (state.Parent != null)
                {
                    state.Parent.ActiveChild = state;
                }

                state.EnterSelf();
            }
        }

        private static void EnterInitialPath(HfsmState state)
        {
            HfsmState initialChild = state.GetInitialChild();
            if (initialChild == null)
            {
                return;
            }

            state.ActiveChild = initialChild;
            initialChild.EnterSelf();
            EnterInitialPath(initialChild);
        }

        private HfsmState ConsumeRequestedTransition()
        {
            HfsmState transition = _requestedTransition;
            _requestedTransition = null;
            return transition;
        }
    }
}
