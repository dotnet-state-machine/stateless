using System;
using System.Collections.Generic;
using System.Linq;
using Stateless.Reflection;

namespace Stateless.Graph
{
    /// <summary>
    /// Class to generate a Markdown table listing the transitions of a state machine
    /// </summary>
    public static class MarkdownTable
    {
        private const string Header = "| Source state | Trigger | Guard | Destination state |";
        private const string Separator = "|---|---|---|---|";

        /// <summary>
        /// Generate a Markdown table (one row per transition) from the state machine info
        /// </summary>
        /// <param name="machineInfo"></param>
        /// <returns></returns>
        public static string Format(StateMachineInfo machineInfo)
        {
            if (machineInfo == null) throw new ArgumentNullException(nameof(machineInfo));

            var lines = new List<string> { Header, Separator };

            foreach (var state in machineInfo.States)
            {
                var source = Escape(state.ToString());

                foreach (var transition in state.FixedTransitions ?? Enumerable.Empty<FixedTransitionInfo>())
                {
                    lines.Add(Row(source, transition.Trigger, transition.GuardConditionsMethodDescriptions,
                        null, transition.DestinationState.ToString()));
                }

                foreach (var transition in state.DynamicTransitions ?? Enumerable.Empty<DynamicTransitionInfo>())
                {
                    var possible = transition.PossibleDestinationStates;
                    if (possible == null || possible.Count == 0)
                    {
                        lines.Add(Row(source, transition.Trigger, transition.GuardConditionsMethodDescriptions,
                            null, "?"));
                        continue;
                    }

                    foreach (var destination in possible)
                    {
                        lines.Add(Row(source, transition.Trigger, transition.GuardConditionsMethodDescriptions,
                            destination.Criterion, destination.DestinationState));
                    }
                }

                foreach (var ignored in state.IgnoredTriggers ?? Enumerable.Empty<IgnoredTransitionInfo>())
                {
                    lines.Add(Row(source, ignored.Trigger, ignored.GuardConditionsMethodDescriptions,
                        null, "(ignored)"));
                }
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string Row(string source, TriggerInfo trigger, IEnumerable<InvocationInfo> guards,
            string criterion, string destination)
        {
            var conditions = (guards ?? Enumerable.Empty<InvocationInfo>())
                .Select(g => g.Description)
                .ToList();

            if (!string.IsNullOrWhiteSpace(criterion))
                conditions.Add(criterion);

            return $"| {source} | {Escape(trigger?.ToString())} | {Escape(string.Join(" && ", conditions))} | {Escape(destination)} |";
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value
                .Replace("|", "\\|")
                .Replace("\r\n", " ")
                .Replace("\n", " ")
                .Replace("\r", " ");
        }
    }
}
