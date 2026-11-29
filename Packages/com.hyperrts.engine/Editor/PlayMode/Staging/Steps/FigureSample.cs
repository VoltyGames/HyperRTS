using System;
using System.IO;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;

namespace HyperRTS.Editor.PlayMode.Staging.Steps;

/// <summary>
/// Writes a TSV row per rendered frame for each figure of a sampled squad: its motion, posture, speed and the
/// clips its halves play, so a pop in a capture can be matched to the clip change behind it.
/// </summary>
internal sealed class FigureSample(string path) : IDisposable
{
    private StreamWriter _writer;

    /// <summary>Writes the rows of <paramref name="unit"/>'s figures; a unit that isn't a squad writes nothing.</summary>
    public void Row(EntityManager entities, Entity unit, int index, string head, float now)
    {
        if (!entities.HasBuffer<SquadFigure>(unit) || !entities.HasBuffer<SquadMember>(unit))
        {
            return;
        }

        _writer ??= Open();
        var figures = entities.GetBuffer<SquadFigure>(unit, true);
        var members = entities.GetBuffer<SquadMember>(unit, true);
        for (var i = 0; i < figures.Length && i < members.Length; i++)
        {
            var figure = figures[i];
            var once = figure.OneShot.Plays(now) ? figure.OneShot.Clip.StartRow : -1;
            _writer.WriteLine(string.Join('\t', head, index, i, figure.State, members[i].Posture, figure.Posture,
                SampleActivity.Format(figure.Motion.Speed), figure.Lower.StartRow, SampleActivity.Format(figure.LowerRate), figure.Upper.StartRow, once,
                figure.Action, figure.Firing ? 1 : 0, figure.Edit.Count));
        }
    }

    public void Dispose() => _writer?.Dispose();

    private StreamWriter Open()
    {
        var writer = new StreamWriter(path);
        writer.WriteLine("frame\ttime\tunit\tfigure\tstate\tposture\tshown\tspeed\tlower\trate\tupper\tonce\taction\tfiring\tedits");
        return writer;
    }
}
