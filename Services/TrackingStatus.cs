using CupheadMusicPlayer.Engine;
using CupheadMusicPlayer.Engine.Memory;

namespace CupheadTrainingApp.Services;

public sealed record TrackingStatus(string Key, string Detail = "", string Time = "");

internal readonly record struct AttemptSample(string Scene, float Time, bool Ending, bool Won,
    float ScoringTime, PointerVersion Version, TrainingLoadout Loadout, bool Loading = false);
