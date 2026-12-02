# Stateless [![Build status](https://github.com/dotnet-state-machine/stateless/actions/workflows/BuildAndTestOnPullRequests.yml/badge.svg)](https://github.com/dotnet-state-machine/stateless/actions/workflows/BuildAndTestOnPullRequests.yml) [![NuGet Pre Release](https://img.shields.io/nuget/vpre/Stateless.svg)](https://www.nuget.org/packages/stateless) [![Join the chat at https://gitter.im/dotnet-state-machine/stateless](https://badges.gitter.im/dotnet-state-machine/stateless.svg)](https://gitter.im/dotnet-state-machine/stateless?utm_source=badge&utm_medium=badge&utm_campaign=pr-badge&utm_content=badge) [![Stack Overflow](https://img.shields.io/badge/stackoverflow-tag-orange.svg)](http://stackoverflow.com/questions/tagged/stateless-state-machine)

**Create *state machines* and lightweight *state machine-based workflows* directly in .NET code:**

```csharp
var phoneCall = new StateMachine<State, Trigger>(State.OffHook);

phoneCall.Configure(State.OffHook)
    .Permit(Trigger.CallDialled, State.Ringing);

phoneCall.Configure(State.Connected)
    .OnEntry(t => StartCallTimer())
    .OnExit(t => StopCallTimer())
    .InternalTransition(Trigger.MuteMicrophone, t => OnMute())
    .InternalTransition(Trigger.UnmuteMicrophone, t => OnUnmute())
    .InternalTransition<int>(_setVolumeTrigger, (volume, t) => OnSetVolume(volume))
    .Permit(Trigger.LeftMessage, State.OffHook)
    .Permit(Trigger.PlacedOnHold, State.OnHold);

// ...

phoneCall.Fire(Trigger.CallDialled);
Assert.AreEqual(State.Ringing, phoneCall.State);
```

This project, as well as the example above, was inspired by [Simple State Machine (Archived)](https://web.archive.org/web/20170814020207/http://simplestatemachine.codeplex.com/).

## Features

Most standard state machine constructs are supported:

 * Generic support for states and triggers of any .NET type (numbers, strings, enums, etc.)
 * Hierarchical states
 * Entry/exit actions for states
 * Guard clauses to support conditional transitions
 * Introspection

Some useful extensions are also provided:

 * Ability to store state externally (for example, in a property tracked by an ORM)
 * Parameterised triggers
 * Reentrant states
 * Export to DOT graph
 * Export to mermaid graph
 * Export to PlantUML graph

### Hierarchical States


In the example below, the `OnHold` state is a substate of the `Connected` state. This means that an `OnHold` call is still connected.

```csharp
phoneCall.Configure(State.OnHold)
    .SubstateOf(State.Connected)
    .Permit(Trigger.TakenOffHold, State.Connected)
    .Permit(Trigger.PhoneHurledAgainstWall, State.PhoneDestroyed);
```

In addition to the `StateMachine.State` property, which will report the precise current state, an `IsInState(State)` method is provided. `IsInState(State)` will take substates into account, so that if the example above was in the `OnHold` state, `IsInState(State.Connected)` would also evaluate to `true`.

### Entry/Exit actions

In the example, the `StartCallTimer()` method will be executed when a call is connected. The `StopCallTimer()` will be executed when call completes (by either hanging up or hurling the phone against the wall.)

The call can move between the `Connected` and `OnHold` states without the `StartCallTimer()` and `StopCallTimer()` methods being called repeatedly because the `OnHold` state is a substate of the `Connected` state.

Entry/Exit action handlers can be supplied with a parameter of type `Transition` that describes the trigger, source and destination states.

### Transition order and exceptions

When a trigger moves the state machine to a different state, Stateless:

1. Evaluates guard clauses and selects the transition.
2. Runs the exit actions of the states being left.
3. Updates `State` (calling the state mutator, if [external state storage](#external-state-storage) is used).
4. Raises `OnTransitioned`.
5. Runs the entry actions of the states being entered, including any initial transitions.
6. Raises `OnTransitionCompleted`.

Entry actions therefore run when `State` already reports the destination state.

Transitions are not rolled back. If an action or event handler throws, the exception propagates to the caller of `Fire`/`FireAsync` and `State` stays as it was at that point: the source state if the exception came from steps 1-2, or the destination state if it came from steps 4-5, even though the remaining entry actions did not run and `OnTransitionCompleted` is not raised.

Keep entry and exit actions lightweight, and don't throw exceptions from them. Use a [guard clause](#guard-clauses) to decide whether a transition is allowed, and model operations that can fail as states (for example, `Provisioning` transitioning to `Provisioned` or `ProvisioningFailed`).

### Internal transitions

Sometimes a trigger needs to be handled, but the state shouldn't change. This is an internal transition. Use `InternalTransition` for this.

### Initial state transitions

A substate can be marked as initial state. When the state machine enters the super state it will also automatically enter the substate. This can be configured like this:

```csharp
    sm.Configure(State.B)
        .InitialTransition(State.C);

    sm.Configure(State.C)
        .SubstateOf(State.B);
```

Due to Stateless' internal structure, it does not know when it is "started". This makes it impossible to handle an initial transition in the traditional way. It is possible to work around this limitation by adding a dummy initial state, and then use Activate() to "start" the state machine.

```csharp
    sm.Configure(InitialState)
        .OnActivate(() => sm.Fire(LetsGo))
        .Permit(LetsGo, StateA)
```


### External State Storage

Stateless is designed to be embedded in various application models. For example, some ORMs place requirements upon where mapped data may be stored, and UI frameworks often require state to be stored in special "bindable" properties. To this end, the `StateMachine` constructor can accept function arguments that will be used to read and write the state values:

```csharp
var stateMachine = new StateMachine<State, Trigger>(
    () => myState.Value,
    s => myState.Value = s);
```

In this example the state machine will use the `myState` object for state storage. The state mutator is called before the destination state's entry actions run (see [Transition order and exceptions](#transition-order-and-exceptions)).

Another example can be found in the JsonExample solution, located in the example folder. 


### Activation / Deactivation

It might be necessary to perform some code before storing the object state, and likewise when restoring the object state. Use `Deactivate` and `Activate` for this. Activation should only be called once before normal operation starts, and once before state storage. 

### Introspection

The state machine can provide a list of the triggers that can be successfully fired within the current state via the `StateMachine.PermittedTriggers` property. Use `StateMachine.GetInfo()` to retrieve information about the state configuration.

### Guard Clauses

The state machine will choose between multiple transitions based on guard clauses, e.g.:

```csharp
phoneCall.Configure(State.OffHook)
    .PermitIf(Trigger.CallDialled, State.Ringing, () => IsValidNumber)
    .PermitIf(Trigger.CallDialled, State.Beeping, () => !IsValidNumber);
```

```csharp
phoneCall.Configure(State.OffHook)
    .PermitIfAsync(Trigger.CallDialled, State.Ringing, async () => await IsValidNumber())
    .PermitIfAsync(Trigger.CallDialled, State.Beeping, async () => !await IsValidNumber());
```

Guard clauses within a state must be mutually exclusive (multiple guard clauses cannot be valid at the same time.) Substates can override transitions by respecifying them, however substates cannot disallow transitions that are allowed by the superstate.

The guard clauses will be evaluated whenever a trigger is fired. Guards should therefore be made side effect free.

### Parameterised Triggers

Strongly-typed parameters can be assigned to triggers:

```csharp
var assignTrigger = stateMachine.SetTriggerParameters<string>(Trigger.Assign);

stateMachine.Configure(State.Assigned)
    .OnEntryFrom(assignTrigger, email => OnAssigned(email));

stateMachine.Fire(assignTrigger, "joe@example.com");
```

Trigger parameters can be used to dynamically select the destination state using the `PermitDynamic()` configuration method.

### Ignored Transitions and Reentrant States

In Stateless, firing a trigger that does not have an allowed transition associated with it will cause an exception to be thrown. This ensures that all transitions are explicitly defined, preventing unintended state changes.

To ignore triggers within certain states, use the `Ignore(TTrigger)` directive:

```csharp
phoneCall.Configure(State.Connected)
    .Ignore(Trigger.CallDialled);
```

Alternatively, a state can be marked reentrant. A reentrant state is one that can transition back into itself. In such cases, the state's exit and entry actions will be executed, providing a way to handle events that require the state to reset or reinitialize.

```csharp
stateMachine.Configure(State.Assigned)
    .PermitReentry(Trigger.Assigned)
    .OnEntry(() => SendEmailToAssignee());
```

A state can also have a conditional reentrant, both synchronous and asynchronous.

```csharp
stateMachine.Configure(State.Assigned)
    .PermitReentryIf(Trigger.Assigned, () => ShouldSendEmailAgain())
    .OnEntry(() => SendEmailToAssignee());
```

```csharp
stateMachine.Configure(State.Assigned)
    .PermitReentryIfAsync(Trigger.Assigned, async () => await ShouldSendEmailAgain())
    .OnEntry(() => SendEmailToAssignee());
```

By default, triggers must be ignored explicitly. To override Stateless's default behaviour of throwing an exception when an unhandled trigger is fired, configure the state machine using the `OnUnhandledTrigger` method:

```csharp
stateMachine.OnUnhandledTrigger((state, trigger) => { });
```

### Dynamic State Transitions and State Re-entry

Dynamic state transitions allow the destination state to be determined at runtime based on trigger parameters or other logic.

```csharp
stateMachine.Configure(State.Start)
    .PermitDynamic(Trigger.CheckScore, () => score < 10 ? State.LowScore : State.HighScore);
```

When a dynamic transition results in the same state as the current state, it effectively becomes a reentrant transition, causing the state's exit and entry actions to execute. This can be useful for scenarios where the state needs to refresh or reset based on certain triggers.

```csharp
stateMachine.Configure(State.Waiting)
    .OnEntry(() => Console.WriteLine($"Elapsed time: {elapsed} seconds..."))
    .PermitDynamic(Trigger.CheckStatus, () => ready ? State.Done : State.Waiting);
```

### State change notifications (events)

Stateless supports 2 types of state machine events:
 * State transition
 * State machine transition completed

#### State transition
```csharp
// Synchronously
stateMachine.OnTransitioned((transition) => { });

// Asynchronously
stateMachine.OnTransitionedAsync((transition) => { return Task.FromResult(0); });
```
This event will be invoked every time the state machine changes state, after `State` has been updated and before entry actions run.

#### State machine transition completed
```csharp
// Synchronously
stateMachine.OnTransitionCompleted((transition) => { });

// Asynchronously
stateMachine.OnTransitionCompletedAsync((transition) => { return Task.FromResult(0); });
```
This event will be invoked at the very end of the trigger handling, after the last entry action has been executed. It is not invoked if an action or event handler throws during the transition.

---

In addition to this, Stateless also provides you with the ability to unregister from state machine events in 3 ways.
 * State transition unregister (sync/async)
 * State machine transition completed (sync/async)
 * State machine unregister from all (sync and async)


#### State machine transition unregister (synchronous)
```csharp
// Keep a reference to the synchronous callback action we want to unregister later.
Action transitionCallbackAction = (transition) => { };
stateMachine.OnTransitionedUnregister(transitionCallbackAction);
```
This method will unregister the specified action callback from the transition event.

#### State machine transition unregister (asynchronous)
```csharp
// Keep a reference to the asynchronous callback function we want to unregister later.
Func<Transition, Task> transitionAsyncCallback = (transition) => { return Task.FromResult(0); };
stateMachine.OnTransitionedAsyncUnregister(transitionAsyncCallback);
````
This method will unregister the specified async function callback from the transition event.

#### State machine transition completed unregister (synchronous)
```csharp
// Keep a reference to the synchronous callback action we want to unregister later.
Action<Transition> transitionCompletedCallbackAction = (transition) => { };
stateMachine.OnTransitionCompletedUnregister(transitionCompletedCallbackAction);
```
This method will unregister the specified action callback from the transition completed event.

#### State machine transition completed unregister (asynchronous)
```csharp
// Keep a reference to to the asynchronous callback function we want to unregister later.
Func<Transition, Task> transitionCompletedAsyncCallback = (transition) => { return Task.FromResult(0); };
stateMachine.OnTransitionCompletedAsyncUnregister(transitionCompletedAsyncCallback);
```
This method will unregister the specified async function callback from the transition completed event.

#### Unregister all registered callbacks (sync and async)
```csharp
stateMachine.UnregisterAllCallbacks();
```
This method will unregister all synchronous and asynchronously registered callbacks from the state machine.

### Export to DOT graph

It can be useful to visualize state machines on runtime. With this approach the code is the authoritative source and state diagrams are by-products which are always up to date.
 
```csharp
phoneCall.Configure(State.OffHook)
    .PermitIf(Trigger.CallDialled, State.Ringing, IsValidNumber);
    
string graph = UmlDotGraph.Format(phoneCall.GetInfo());
```

The `UmlDotGraph.Format()` method returns a string representation of the state machine in the [DOT graph language](https://en.wikipedia.org/wiki/DOT_(graph_description_language)), e.g.:

```dot
digraph {
  OffHook -> Ringing [label="CallDialled [IsValidNumber]"];
}
```

This can then be rendered by tools that support the DOT graph language, such as the [dot command line tool](http://www.graphviz.org/doc/info/command.html) from [graphviz.org](http://www.graphviz.org) or [viz.js](https://github.com/mdaines/viz.js). See http://www.webgraphviz.com for instant gratification.
Command line example: `dot -T pdf -o phoneCall.pdf phoneCall.dot` to generate a PDF file.

### Export to Mermaid graph

Mermaid graphs can also be generated from state machines.
 
```csharp
phoneCall.Configure(State.OffHook)
    .PermitIf(Trigger.CallDialled, State.Ringing);
    
string graph = MermaidGraph.Format(phoneCall.GetInfo());
```

The `MermaidGraph.Format()` method returns a string representation of the state machine in the [Mermaid](https://docs.github.com/en/get-started/writing-on-github/working-with-advanced-formatting/creating-diagrams#creating-mermaid-diagrams), e.g.:

```
stateDiagram-v2
     [*] --> OffHook
    OffHook --> Ringing : CallDialled
```

This can be rendered by GitHub markdown or an engine such as [Obsidian](https://github.com/obsidianmd).

``` mermaid
stateDiagram-v2
     [*] --> OffHook
    OffHook --> Ringing : CallDialled
```

### Export to PlantUML graph

[PlantUML](https://plantuml.com/state-diagram) state diagrams can also be generated from state machines.

```csharp
phoneCall.Configure(State.OffHook)
    .PermitIf(Trigger.CallDialled, State.Ringing, IsValidNumber);

string graph = PlantUmlGraph.Format(phoneCall.GetInfo());
```

The `PlantUmlGraph.Format()` method returns a string representation of the state machine as a PlantUML state diagram, e.g.:

```plantuml
@startuml
state OffHook
state Ringing
OffHook --> Ringing : CallDialled [IsValidNumber]
[*] --> OffHook
@enduml
```

Superstates are written as composite states (including nested ones), `PermitDynamic()` transitions as `<<choice>>` nodes, and entry/exit actions as state descriptions (`OffHook : entry / StartTimer`). States whose names are not valid PlantUML identifiers (for example, names containing spaces) are given an alias and declared with their original name, e.g. `state "Off Hook" as OffHook`.

An optional direction can be passed: `PlantUmlGraph.Format(phoneCall.GetInfo(), PlantUmlGraphDirection.LeftToRight)`.

The output can be rendered with the [PlantUML command line tool](https://plantuml.com/command-line) (e.g. `java -jar plantuml.jar phoneCall.puml` to generate a PNG file), a PlantUML server, or PlantUML plugins for IDEs and wikis.

### Async triggers

On platforms that provide `Task<T>`, the `StateMachine` supports `async` entry/exit actions and so on:

```csharp
stateMachine.Configure(State.Assigned)
    .OnEntryAsync(async () => await SendEmailToAssignee());
```

Asynchronous handlers must be registered using the `*Async()` methods in these cases.

To fire a trigger that invokes asynchronous actions, the `FireAsync()` method must be used:

```csharp
await stateMachine.FireAsync(Trigger.Assigned);
```

**Note:** while `StateMachine` may be used _asynchronously_, it remains single-threaded and may not be used _concurrently_ by multiple threads.

## Advanced Features ##

### Retaining the SynchronizationContext ###
In specific situations where all handler methods must be invoked with the consumer's `SynchronizationContext`, set the `RetainSynchronizationContext` property on creation:

```csharp
var stateMachine = new StateMachine<State, Trigger>(initialState)
{
    RetainSynchronizationContext = true
};
```

Setting this is vital within a Microsoft Orleans Grain for example, which requires the `SynchronizationContext` in order to make calls to other Grains.

### FiringMode.Serial
By default, Stateless is **NOT** thread-safe.
`FiringMode.Serial` ensures thread-safety for Fire()/FireAsync(), however reading the State Machine's state from multiple threads may still be unsafe and require aditional locks.

In `FiringMode.Serial` triggers are sequentially ran on a separate worker task. So all calls to Fire / FireAsync return as soon as the trigger is enqueued. 

If you need to wait for the trigger to be ran or catch its specific exceptions, use `await FireAndWaitAsync(trigger)`. Warning, if you call and await `FireAndWaitAsync` inside a state transition event, you risk deadlocking (because the current transition now waits for a future transition to be completed).

If you need to await the triggers processing task or catch exceptions, you can use `await GetSerialEventsWorkerTask()`.

**Important**: If an unexpected exception is thrown durring the processing of triggers, the faulting trigger is dequeued and the worker task halts (possibly locking tasks waiting via `await FireAndWaitAsync(trigger)`).  
If you need to resume execution, you can call the parameterless Fire method.  
If you need to cancel all the unexecuted triggers still pending, you can call `CancelPendingTriggers()`.

## Building

Stateless runs on .NET runtime version 4+ and practically all modern .NET platforms by targeting .NET Framework 4.6.2, .NET Standard 2.0, and .NET 8.0, 9.0, 10.0 and 11.0. Visual Studio 2017 or later is required to build the solution.


## Contributing

We welcome contributions to this project. Check [CONTRIBUTING.md](CONTRIBUTING.md) for more info.


## Project Goals

This page is an almost-complete description of Stateless, and its explicit aim is to remain minimal.

Please use the issue tracker or the Discussions page if you'd like to report problems or discuss features.

(_Why the name? Stateless implements the set of rules regarding state transitions, but, at least when the delegate version of the constructor is used, doesn't maintain any internal state itself._)
