namespace Itaihr.Core.Services;

public enum LinkState { Alive, Dead, Unknown }

public sealed record LinkProbe(LinkState State, int Status, string Detail);

public interface ILinkChecker
{
    Task<LinkProbe> CheckAsync(string url, CancellationToken ct = default);
}
