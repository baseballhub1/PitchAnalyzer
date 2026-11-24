using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Interfaces
{
    public interface IPoseProvider
    {
        Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default);
    }
}
