using System;
using Stateless.Graph;
using Xunit;

namespace Stateless.Tests
{
    public class MermaidParserFixture
    {
        enum State { A, B, C }
        enum Trigger { X, Y }

        [Fact]
        public void SimpleTransitions()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "    [*] --> A\n" +
                "    A --> B : X\n" +
                "    B --> C : Y\n");

            Assert.Equal("A", sm.State);

            sm.Fire("X");
            Assert.Equal("B", sm.State);

            sm.Fire("Y");
            Assert.Equal("C", sm.State);
        }

        [Fact]
        public void ReentryTransition()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> A\n" +
                "A --> A : Tick\n");

            Assert.True(sm.CanFire("Tick"));
            sm.Fire("Tick");
            Assert.Equal("A", sm.State);
            Assert.Contains("| A | Tick |  | A |", sm.ToMarkdownTable());
        }

        [Fact]
        public void CommentsBlankLinesDirectionAndAliasAreIgnored()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "\n" +
                "    %% a comment\n" +
                "    direction LR\n" +
                "    state \"First state\" as A\n" +
                "    [*] --> A\n" +
                "    A --> B : X\n");

            sm.Fire("X");
            Assert.Equal("B", sm.State);
        }

        [Fact]
        public void CompositeStateWithInitialSubstate()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> Start\n" +
                "Start --> Outer : Go\n" +
                "state Outer {\n" +
                "    [*] --> Inner1\n" +
                "    Inner1 --> Inner2 : Next\n" +
                "}\n" +
                "Outer --> Done : Finish\n");

            sm.Fire("Go");
            Assert.Equal("Inner1", sm.State);

            sm.Fire("Next");
            Assert.Equal("Inner2", sm.State);

            // Finish is configured on the superstate, so it is available from a substate.
            sm.Fire("Finish");
            Assert.Equal("Done", sm.State);
        }

        [Fact]
        public void TransitionToEndMarkerIsAccepted()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> A\n" +
                "A --> B : X\n" +
                "B --> [*]\n");

            sm.Fire("X");
            Assert.Equal("B", sm.State);
        }

        [Fact]
        public void EnumParsersMapNamesToEnumValues()
        {
            var sm = MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> A\n" +
                "A --> B : X\n",
                s => (State)Enum.Parse(typeof(State), s),
                s => (Trigger)Enum.Parse(typeof(Trigger), s));

            Assert.Equal(State.A, sm.State);

            sm.Fire(Trigger.X);
            Assert.Equal(State.B, sm.State);
        }

        [Fact]
        public void TransitionWithoutTriggerThrowsWithLineNumber()
        {
            var ex = Assert.Throws<FormatException>(() => MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> A\n" +
                "A --> B\n"));

            Assert.Contains("line 3", ex.Message);
        }

        [Fact]
        public void UnsupportedSyntaxThrowsWithLineNumber()
        {
            var ex = Assert.Throws<FormatException>(() => MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> A\n" +
                "state Fork <<fork>>\n"));

            Assert.Contains("line 3", ex.Message);
        }

        [Fact]
        public void MissingHeaderThrows()
        {
            Assert.Throws<FormatException>(() => MermaidParser.Parse("[*] --> A\nA --> B : X\n"));
        }

        [Fact]
        public void UnclosedCompositeStateThrows()
        {
            Assert.Throws<FormatException>(() => MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "[*] --> Outer\n" +
                "state Outer {\n" +
                "    [*] --> Inner\n"));
        }

        [Fact]
        public void MissingInitialStateThrows()
        {
            Assert.Throws<InvalidOperationException>(() => MermaidParser.Parse(
                "stateDiagram-v2\n" +
                "A --> B : X\n"));
        }

        [Fact]
        public void NullDiagramThrows()
        {
            Assert.Throws<ArgumentNullException>(() => MermaidParser.Parse(null));
        }
    }
}
