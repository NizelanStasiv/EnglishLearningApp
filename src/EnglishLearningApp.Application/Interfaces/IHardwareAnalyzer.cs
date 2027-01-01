using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IHardwareAnalyzer
{
    Task<HardwareProfile> AnalyzeAsync(CancellationToken cancellationToken = default);
    Task<HardwareProfile> RefreshAsync(CancellationToken cancellationToken = default);
}
