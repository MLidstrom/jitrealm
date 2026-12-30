using JitRealm.Mud.Configuration;

namespace JitRealm.Mud.Security;

/// <summary>
/// Security policy configuration for world code sandboxing.
/// Security is always enforced - no bypass options.
/// </summary>
public sealed class SecurityPolicy
{
    /// <summary>
    /// Default timeout for hook execution (OnLoad, OnEnter, OnLeave, etc.).
    /// </summary>
    public TimeSpan HookTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Default timeout for callout execution.
    /// </summary>
    public TimeSpan CalloutTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Default timeout for heartbeat execution.
    /// </summary>
    public TimeSpan HeartbeatTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Namespaces that are blocked from world code.
    /// </summary>
    public static IReadOnlySet<string> ForbiddenNamespaces { get; } = new HashSet<string>
    {
        "System.IO",
        "System.Net",
        "System.Net.Http",
        "System.Net.Sockets",
        "System.Net.NetworkInformation",
        "System.Diagnostics",
        "System.Diagnostics.Process",
        "System.Reflection",
        "System.Runtime.InteropServices",
        "System.Runtime.Loader",
        "Microsoft.CodeAnalysis",
        "Microsoft.CSharp"
    };

    /// <summary>
    /// Specific types that are blocked from world code.
    /// </summary>
    public static IReadOnlySet<string> ForbiddenTypes { get; } = new HashSet<string>
    {
        "System.Console",
        "System.Environment",
        "System.AppDomain",
        "System.Activator",
        "System.Type",
        "System.Reflection.Assembly",
        "System.Reflection.MethodInfo",
        "System.Reflection.FieldInfo",
        "System.Reflection.PropertyInfo",
        "System.Reflection.ConstructorInfo",
        "System.Reflection.MemberInfo",
        "System.Reflection.BindingFlags",
        "System.Threading.Thread",
        "System.Threading.ThreadPool",
        "System.Threading.Tasks.Parallel",
        "System.Runtime.CompilerServices.Unsafe"
    };

    /// <summary>
    /// The driver's own classes and structs that world code may use. World code is compiled
    /// against the whole driver, so anything not listed here is refused. Interfaces, enums,
    /// delegates and attributes are always allowed. Do not add a class that reads or writes
    /// files, accounts, settings or the network.
    /// </summary>
    public static IReadOnlySet<string> AllowedDriverTypes { get; } = new HashSet<string>
    {
        "JitRealm.Mud.AI.NeedLevel",
        "JitRealm.Mud.AI.GoalImportance",
        "JitRealm.Mud.AI.GoalPlan",
        "JitRealm.Mud.AI.NpcCommandExecutor",
        "JitRealm.Mud.AI.NpcContext",
        "JitRealm.Mud.AI.NpcGoal",
        "JitRealm.Mud.AI.NpcNeed",
        "JitRealm.Mud.AI.Relatives",
        "JitRealm.Mud.AI.RoomEvent",
        "JitRealm.Mud.AI.StepEvaluation",
        "JitRealm.Mud.AI.TraceCategory",
        "JitRealm.Mud.Grammar",
        "JitRealm.Mud.ItemFormatter",
        "JitRealm.Mud.LocalCommandInfo",
        "JitRealm.Mud.MudObjectBase",
        "JitRealm.Mud.Names",
        "JitRealm.Mud.PathResult",
        "JitRealm.Mud.Perception",
        "JitRealm.Mud.WorldLog",
    };

    /// <summary>
    /// Default security policy instance.
    /// </summary>
    public static SecurityPolicy Default { get; } = new();

    /// <summary>
    /// Create a policy from configuration. Values of zero or less keep the default.
    /// </summary>
    public static SecurityPolicy From(SecuritySettings settings)
    {
        static TimeSpan Ms(int value, TimeSpan fallback) =>
            value > 0 ? TimeSpan.FromMilliseconds(value) : fallback;

        return new SecurityPolicy
        {
            HookTimeout = Ms(settings.HookTimeoutMs, Default.HookTimeout),
            CalloutTimeout = Ms(settings.CallOutTimeoutMs, Default.CalloutTimeout),
            HeartbeatTimeout = Ms(settings.HeartbeatTimeoutMs, Default.HeartbeatTimeout)
        };
    }
}
