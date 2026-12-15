using System;
using System.Linq;
using Stateless.Graph;
using Stateless.Reflection;
using Xunit;

namespace Stateless.Tests
{
    public class MarkdownTableFixture
    {
        enum State { A, B, C }
        enum Trigger { X, Y, Z }

        bool IsTrue() => true;

        static string Table(params string[] rows)
        {
            var lines = new[] { "| Source state | Trigger | Guard | Destination state |", "|---|---|---|---|" }
                .Concat(rows);
            return string.Join(Environment.NewLine, lines);
        }

        [Fact]
        public void SimpleTransition()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).Permit(Trigger.X, State.B);

            var expected = Table("| A | X |  | B |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void TransitionWithGuard()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).PermitIf(Trigger.X, State.B, IsTrue, "IsTrue");

            var expected = Table("| A | X | IsTrue | B |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void ReentryTransitionPointsToSourceState()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).PermitReentry(Trigger.Y);

            var expected = Table("| A | Y |  | A |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void InternalTransitionPointsToSourceState()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).InternalTransition(Trigger.Z, () => { });

            // InternalTransition(trigger, action) is stored with an always-true guard (t => true),
            // which has no description, so it is rendered with the default "Function" text.
            var expected = Table("| A | Z | Function | A |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void IgnoredTrigger()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.B).Ignore(Trigger.Z);

            var expected = Table("| B | Z |  | (ignored) |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void DynamicTransitionListsEachPossibleDestination()
        {
            var possible = new DynamicStateInfos();
            possible.Add(State.B, "crit B");
            possible.Add(State.C, "crit C");

            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).PermitDynamic(Trigger.X, () => State.B, "selector", possible);

            var expected = Table(
                "| A | X | crit B | B |",
                "| A | X | crit C | C |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void DynamicTransitionWithoutPossibleStatesShowsQuestionMark()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).PermitDynamic(Trigger.X, () => State.B);

            var expected = Table("| A | X |  | ? |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void PipeCharactersAreEscaped()
        {
            var sm = new StateMachine<string, string>("a|b");
            sm.Configure("a|b").Permit("go", "c");

            var expected = Table("| a\\|b | go |  | c |");

            Assert.Equal(expected, MarkdownTable.Format(sm.GetInfo()));
        }

        [Fact]
        public void ToMarkdownTableMatchesFormat()
        {
            var sm = new StateMachine<State, Trigger>(State.A);
            sm.Configure(State.A).Permit(Trigger.X, State.B);

            Assert.Equal(MarkdownTable.Format(sm.GetInfo()), sm.ToMarkdownTable());
        }

        [Fact]
        public void EmptyMachineProducesHeaderOnly()
        {
            var sm = new StateMachine<State, Trigger>(State.A);

            Assert.Equal(Table(), MarkdownTable.Format(sm.GetInfo()));
        }
    }
}
