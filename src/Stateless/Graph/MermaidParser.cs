using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stateless.Graph
{
    /// <summary>
    /// Builds a state machine from a Mermaid <c>stateDiagram-v2</c> definition.
    /// Supported syntax: transitions with a trigger label (<c>A --> B : Trigger</c>),
    /// self-transitions (reentry), initial states (<c>[*] --> A</c>), composite states
    /// (<c>state P { ... }</c>) with their own initial state, state aliases
    /// (<c>state "Description" as A</c>), comments (<c>%%</c>) and <c>direction</c>.
    /// </summary>
    public static class MermaidParser
    {
        private const string StartMarker = "[*]";

        private static readonly Regex HeaderRegex = new Regex(@"^stateDiagram(-v2)?$");
        private static readonly Regex DirectionRegex = new Regex(@"^direction\s+\w+$");
        private static readonly Regex CompositeStartRegex = new Regex(@"^state\s+([\w.]+)\s*\{$");
        private static readonly Regex StateAliasRegex = new Regex(@"^state\s+""[^""]*""\s+as\s+([\w.]+)$");
        private static readonly Regex StateDeclRegex = new Regex(@"^state\s+([\w.]+)$");
        private static readonly Regex TransitionRegex =
            new Regex(@"^(\[\*\]|[\w.]+)\s*-->\s*(\[\*\]|[\w.]+)\s*(?::\s*(.+))?$");

        /// <summary>
        /// Build a state machine whose states and triggers are plain strings.
        /// </summary>
        /// <param name="mermaid">Mermaid <c>stateDiagram-v2</c> text.</param>
        public static StateMachine<string, string> Parse(string mermaid)
        {
            return Parse(mermaid, s => s, s => s);
        }

        /// <summary>
        /// Build a state machine, converting state and trigger names with the given functions
        /// (for example <c>s =&gt; (State)Enum.Parse(typeof(State), s)</c>).
        /// </summary>
        /// <param name="mermaid">Mermaid <c>stateDiagram-v2</c> text.</param>
        /// <param name="stateParser">Converts a state name from the diagram to <typeparamref name="TState"/>.</param>
        /// <param name="triggerParser">Converts a transition label from the diagram to <typeparamref name="TTrigger"/>.</param>
        public static StateMachine<TState, TTrigger> Parse<TState, TTrigger>(
            string mermaid,
            Func<string, TState> stateParser,
            Func<string, TTrigger> triggerParser)
        {
            if (stateParser == null) throw new ArgumentNullException(nameof(stateParser));
            if (triggerParser == null) throw new ArgumentNullException(nameof(triggerParser));

            return Build(ReadModel(mermaid), stateParser, triggerParser);
        }

        private static Model ReadModel(string mermaid)
        {
            if (mermaid == null) throw new ArgumentNullException(nameof(mermaid));

            var model = new Model();
            var stack = new Stack<string>();
            var lines = mermaid.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            var headerSeen = false;

            for (var i = 0; i < lines.Length; i++)
            {
                var lineNo = i + 1;
                var line = lines[i].Trim();

                if (line.Length == 0 || line.StartsWith("%%", StringComparison.Ordinal))
                    continue;

                if (!headerSeen)
                {
                    if (!HeaderRegex.IsMatch(line))
                        throw Error(lineNo, "expected 'stateDiagram-v2' header");
                    headerSeen = true;
                    continue;
                }

                if (DirectionRegex.IsMatch(line))
                    continue;

                if (line == "}")
                {
                    if (stack.Count == 0) throw Error(lineNo, "unexpected '}'");
                    stack.Pop();
                    continue;
                }

                Match m;
                if ((m = CompositeStartRegex.Match(line)).Success)
                {
                    var name = m.Groups[1].Value;
                    Attach(model, stack, name, lineNo);
                    stack.Push(name);
                    continue;
                }

                if ((m = StateAliasRegex.Match(line)).Success || (m = StateDeclRegex.Match(line)).Success)
                {
                    Attach(model, stack, m.Groups[1].Value, lineNo);
                    continue;
                }

                if ((m = TransitionRegex.Match(line)).Success)
                {
                    AddTransition(model, stack, m, lineNo);
                    continue;
                }

                throw Error(lineNo, $"unsupported syntax '{line}'");
            }

            if (!headerSeen)
                throw new FormatException("Mermaid: missing 'stateDiagram-v2' header.");
            if (stack.Count > 0)
                throw new FormatException($"Mermaid: composite state '{stack.Peek()}' is not closed with '}}'.");

            return model;
        }

        private static void AddTransition(Model model, Stack<string> stack, Match m, int lineNo)
        {
            var from = m.Groups[1].Value;
            var to = m.Groups[2].Value;
            var label = m.Groups[3].Success ? m.Groups[3].Value.Trim() : null;

            if (from == StartMarker && to == StartMarker)
                throw Error(lineNo, "'[*] --> [*]' is not supported");

            // Transition to the end marker: the source state is still part of the machine.
            if (to == StartMarker)
            {
                Attach(model, stack, from, lineNo);
                return;
            }

            // Initial transition: top level sets the machine's initial state,
            // inside a composite state it sets that composite's initial substate.
            if (from == StartMarker)
            {
                if (stack.Count == 0)
                {
                    if (model.Initial != null) throw Error(lineNo, "initial state defined more than once");
                    model.Initial = to;
                }
                else
                {
                    var parent = stack.Peek();
                    if (model.CompositeInitials.ContainsKey(parent))
                        throw Error(lineNo, $"composite state '{parent}' has more than one initial state");
                    model.CompositeInitials[parent] = to;
                }

                Attach(model, stack, to, lineNo);
                return;
            }

            if (string.IsNullOrEmpty(label))
                throw Error(lineNo, $"transition '{from} --> {to}' has no trigger label (use 'A --> B : Trigger')");

            Attach(model, stack, from, lineNo);
            Attach(model, stack, to, lineNo);
            model.Edges.Add(new Edge { From = from, To = to, Trigger = label });
        }

        private static void Attach(Model model, Stack<string> stack, string state, int lineNo)
        {
            if (stack.Count == 0) return;

            var parent = stack.Peek();
            if (state == parent)
                throw Error(lineNo, $"state '{state}' cannot be nested in itself");

            string existing;
            if (model.Parents.TryGetValue(state, out existing) && existing != parent)
                throw Error(lineNo, $"state '{state}' already belongs to composite state '{existing}'");

            model.Parents[state] = parent;
        }

        private static StateMachine<TState, TTrigger> Build<TState, TTrigger>(
            Model model,
            Func<string, TState> stateParser,
            Func<string, TTrigger> triggerParser)
        {
            if (model.Initial == null)
                throw new InvalidOperationException(
                    "Mermaid diagram has no initial state (add '[*] --> State' at the top level).");

            var machine = new StateMachine<TState, TTrigger>(stateParser(model.Initial));

            foreach (var pair in model.Parents)
                machine.Configure(stateParser(pair.Key)).SubstateOf(stateParser(pair.Value));

            foreach (var pair in model.CompositeInitials)
                machine.Configure(stateParser(pair.Key)).InitialTransition(stateParser(pair.Value));

            foreach (var edge in model.Edges)
            {
                var source = stateParser(edge.From);
                var trigger = triggerParser(edge.Trigger);

                if (edge.From == edge.To)
                    machine.Configure(source).PermitReentry(trigger);
                else
                    machine.Configure(source).Permit(trigger, stateParser(edge.To));
            }

            return machine;
        }

        private static FormatException Error(int lineNo, string message)
        {
            return new FormatException($"Mermaid, line {lineNo}: {message}.");
        }

        private sealed class Model
        {
            public string Initial;
            public readonly List<Edge> Edges = new List<Edge>();
            public readonly Dictionary<string, string> Parents = new Dictionary<string, string>();
            public readonly Dictionary<string, string> CompositeInitials = new Dictionary<string, string>();
        }

        private sealed class Edge
        {
            public string From;
            public string To;
            public string Trigger;
        }
    }
}
