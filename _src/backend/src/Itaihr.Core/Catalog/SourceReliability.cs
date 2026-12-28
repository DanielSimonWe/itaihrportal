using System.Text.Json;
using Itaihr.Core.Domain;

namespace Itaihr.Core.Catalog;

public static class SourceReliability
{
    public const int SampleFloor = 20;
    public const int SampleThreshold = 70;

    public static ReliabilityReport Evaluate(ImportSource source, int sampleThreshold = SampleThreshold)
    {
        var factors = new List<ReliabilityFactor>();
        var employerAts = source.SourceType is "greenhouse" or "lever" or "ashby" or "smartrecruiters" or "personio" or "workday";
        factors.Add(new ReliabilityFactor("Arbeitgeber-Schnittstelle", employerAts ? 30 : 0, 30,
            employerAts ? "Öffentliche Bewerbungsschnittstelle des Arbeitgebers" : "Keine direkte Arbeitgeber-Schnittstelle"));
        factors.Add(new ReliabilityFactor("Nutzung bestätigt", source.UsageAllowed ? 15 : 0, 15,
            source.UsageAllowed ? "Quelle ist zur Nutzung freigegeben" : "Nutzung noch nicht bestätigt"));
        var checkedJobs = Math.Max(source.JobsChecked, 0);
        var history = 0;
        if (checkedJobs > 0)
        {
            var acceptRate = source.JobsAccepted / (double)checkedJobs;
            history = (int)Math.Round(acceptRate * 25);
        }
        factors.Add(new ReliabilityFactor("Bisherige Prüfungen", history, 25,
            checkedJobs == 0 ? "Noch keine abgeschlossenen Prüfungen" : $"{source.JobsAccepted} von {checkedJobs} geprüften Stellen übernommen"));
        var rejectPenalty = source.JobsRejected >= 3 ? 0 : 10;
        factors.Add(new ReliabilityFactor("Ablehnungen", rejectPenalty, 10,
            source.JobsRejected >= 3 ? "Mehrere Stellen dieser Quelle wurden abgelehnt" : "Keine auffällige Ablehnungsquote"));
        var stable = source.LastError is null && source.LastSuccessAt is not null ? 10 : 0;
        factors.Add(new ReliabilityFactor("Letzter Abruf", stable, 10,
            stable == 10 ? "Letzter Abruf war erfolgreich" : "Noch kein stabiler erfolgreicher Abruf"));
        var known = source.DiscoveredVia is null or "catalog" ? 10 : 5;
        factors.Add(new ReliabilityFactor("Herkunft", known, 10,
            known == 10 ? "Quelle stammt aus dem bekannten Arbeitgeberbestand" : "Quelle wurde neu entdeckt und bleibt unter enger Prüfung"));

        var score = Math.Clamp(factors.Sum(x => x.Points), 0, 100);
        var full = score < sampleThreshold || checkedJobs < 5 || source.JobsRejected >= 3;
        var sample = full ? 100 : Math.Max(SampleFloor, 100 - score);
        return new ReliabilityReport(score, full ? "full" : "sample", sample, factors);
    }

    public static void Apply(ImportSource source, ReliabilityReport report, int sampleThreshold = SampleThreshold)
    {
        source.AutoPublish = false;
        source.ReliabilityScore = report.Score;
        source.CheckMode = report.CheckMode;
        source.SamplePercent = report.SamplePercent;
        source.TrustLevel = report.Score >= sampleThreshold ? 1 : 0;
        source.ReliabilityJson = JsonSerializer.Serialize(report);
    }

    public static bool MustCheck(ImportSource source, Guid jobId, int sampleFloor = SampleFloor)
    {
        if (source.AutoPublish) source.AutoPublish = false;
        if (source.CheckMode != "sample" || source.SamplePercent >= 100) return true;
        var bucket = Math.Abs(jobId.GetHashCode()) % 100;
        return bucket < Math.Max(Math.Max(SampleFloor, sampleFloor), source.SamplePercent);
    }
}

public sealed record ReliabilityFactor(string Name, int Points, int Max, string Detail);
public sealed record ReliabilityReport(int Score, string CheckMode, int SamplePercent, List<ReliabilityFactor> Factors);
