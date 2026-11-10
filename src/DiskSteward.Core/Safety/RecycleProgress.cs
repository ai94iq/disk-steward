namespace DiskSteward.Core.Safety;

// How far a recycle has got: items handed to Windows so far out of those that passed the
// checks. CurrentPath is the first item of the batch now with Windows; null once it returns.
public sealed record RecycleProgress(int Done, int Total, string? CurrentPath);
