namespace Business.Battle
{
    internal sealed partial class CharacterBattleHfsm
    {
        private sealed class StateTreeNodes
        {
            internal RootState Root { get; }
            internal AliveState Alive { get; }
            internal LocomotionState Locomotion { get; }
            internal GroundedState Grounded { get; }
            internal AirborneState Airborne { get; }
            internal AttackState Attack { get; }
            internal ReactionState Reaction { get; }
            internal AirborneHurtState AirborneHurt { get; }
            internal DeadState Dead { get; }
            internal DeadAirborneState DeadAirborne { get; }
            internal IdleState Idle { get; }
            internal RunState Run { get; }
            internal AirborneIdleState AirborneIdle { get; }
            internal AirborneRunState AirborneRun { get; }
            internal GroundedAttackState GroundedAttack { get; }
            internal AirborneAttackState AirborneAttack { get; }
            internal GroundedHurtState GroundedHurt { get; }
            internal JifeiState Jifei0 { get; }
            internal JifeiState Jifei1 { get; }
            internal JifeiState Jifei2 { get; }
            internal JifeiState Jifei3 { get; }
            internal KnockdownState Knockdown { get; }
            internal GetupState Getup { get; }
            internal GroundedDeathState GroundedDeath { get; }
            internal DeadJifeiState DeadJifei0 { get; }
            internal DeadJifeiState DeadJifei1 { get; }
            internal DeadJifeiState DeadJifei2 { get; }
            internal DeadJifeiState DeadJifei3 { get; }

            internal StateTreeNodes(
                RootState root,
                AliveState alive,
                LocomotionState locomotion,
                GroundedState grounded,
                AirborneState airborne,
                AttackState attack,
                ReactionState reaction,
                AirborneHurtState airborneHurt,
                DeadState dead,
                DeadAirborneState deadAirborne,
                IdleState idle,
                RunState run,
                AirborneIdleState airborneIdle,
                AirborneRunState airborneRun,
                GroundedAttackState groundedAttack,
                AirborneAttackState airborneAttack,
                GroundedHurtState groundedHurt,
                JifeiState jifei0,
                JifeiState jifei1,
                JifeiState jifei2,
                JifeiState jifei3,
                KnockdownState knockdown,
                GetupState getup,
                GroundedDeathState groundedDeath,
                DeadJifeiState deadJifei0,
                DeadJifeiState deadJifei1,
                DeadJifeiState deadJifei2,
                DeadJifeiState deadJifei3)
            {
                Root = root;
                Alive = alive;
                Locomotion = locomotion;
                Grounded = grounded;
                Airborne = airborne;
                Attack = attack;
                Reaction = reaction;
                AirborneHurt = airborneHurt;
                Dead = dead;
                DeadAirborne = deadAirborne;
                Idle = idle;
                Run = run;
                AirborneIdle = airborneIdle;
                AirborneRun = airborneRun;
                GroundedAttack = groundedAttack;
                AirborneAttack = airborneAttack;
                GroundedHurt = groundedHurt;
                Jifei0 = jifei0;
                Jifei1 = jifei1;
                Jifei2 = jifei2;
                Jifei3 = jifei3;
                Knockdown = knockdown;
                Getup = getup;
                GroundedDeath = groundedDeath;
                DeadJifei0 = deadJifei0;
                DeadJifei1 = deadJifei1;
                DeadJifei2 = deadJifei2;
                DeadJifei3 = deadJifei3;
            }
        }

        private StateTreeNodes BuildStateTree(
            float moveSpeed,
            BattleState state,
            CharacterDefinition characterDefinition,
            float gravity,
            AirborneReactionRuleDefinition airborneReactionRules,
            CharacterRecoveryRuleDefinition recoveryRules)
        {
            RootState root = new RootState(this);
            AliveState alive = new AliveState(this);
            LocomotionState locomotion = new LocomotionState(this, moveSpeed);
            GroundedState grounded = new GroundedState(this);
            AirborneState airborne = new AirborneState(this);
            AttackState attack = new AttackState(this, characterDefinition);
            ReactionState reaction = new ReactionState(
                this,
                state,
                _xMin,
                _xMax,
                _zMin,
                _zMax,
                gravity,
                _airborneHurtPhaseTiming,
                airborneReactionRules,
                recoveryRules);
            AirborneHurtState airborneHurt = new AirborneHurtState(this);
            DeadState dead = new DeadState(this);
            DeadAirborneState deadAirborne = new DeadAirborneState(this);

            IdleState idle = new IdleState(this);
            RunState run = new RunState(this);
            AirborneIdleState airborneIdle = new AirborneIdleState(this);
            AirborneRunState airborneRun = new AirborneRunState(this);
            GroundedAttackState groundedAttack = new GroundedAttackState(this);
            AirborneAttackState airborneAttack = new AirborneAttackState(this);
            GroundedHurtState groundedHurt = new GroundedHurtState(this);
            JifeiState jifei0 = new JifeiState(this, "Jifei0");
            JifeiState jifei1 = new JifeiState(this, "Jifei1");
            JifeiState jifei2 = new JifeiState(this, "Jifei2");
            JifeiState jifei3 = new JifeiState(this, "Jifei3");
            KnockdownState knockdown = new KnockdownState(this);
            GetupState getup = new GetupState(this);
            GroundedDeathState groundedDeath = new GroundedDeathState(this);
            DeadJifeiState deadJifei0 = new DeadJifeiState(this, "Jifei0");
            DeadJifeiState deadJifei1 = new DeadJifeiState(this, "Jifei1");
            DeadJifeiState deadJifei2 = new DeadJifeiState(this, "Jifei2");
            DeadJifeiState deadJifei3 = new DeadJifeiState(this, "Jifei3");

            root.AddChild(alive);
            root.AddChild(dead);

            alive.AddChild(locomotion);
            alive.AddChild(attack);
            alive.AddChild(reaction);

            locomotion.AddChild(grounded);
            locomotion.AddChild(airborne);
            grounded.AddChild(idle);
            grounded.AddChild(run);
            airborne.AddChild(airborneIdle);
            airborne.AddChild(airborneRun);

            attack.AddChild(groundedAttack);
            attack.AddChild(airborneAttack);

            reaction.AddChild(groundedHurt);
            reaction.AddChild(airborneHurt);
            reaction.AddChild(knockdown);
            reaction.AddChild(getup);
            airborneHurt.AddChild(jifei0);
            airborneHurt.AddChild(jifei1);
            airborneHurt.AddChild(jifei2);
            airborneHurt.AddChild(jifei3);

            dead.AddChild(groundedDeath);
            dead.AddChild(deadAirborne);
            deadAirborne.AddChild(deadJifei0);
            deadAirborne.AddChild(deadJifei1);
            deadAirborne.AddChild(deadJifei2);
            deadAirborne.AddChild(deadJifei3);

            return new StateTreeNodes(
                root,
                alive,
                locomotion,
                grounded,
                airborne,
                attack,
                reaction,
                airborneHurt,
                dead,
                deadAirborne,
                idle,
                run,
                airborneIdle,
                airborneRun,
                groundedAttack,
                airborneAttack,
                groundedHurt,
                jifei0,
                jifei1,
                jifei2,
                jifei3,
                knockdown,
                getup,
                groundedDeath,
                deadJifei0,
                deadJifei1,
                deadJifei2,
                deadJifei3);
        }
    }
}
