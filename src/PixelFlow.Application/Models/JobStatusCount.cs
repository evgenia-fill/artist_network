using PixelFlow.Domain.Entities;

namespace PixelFlow.Application.Models;

public sealed record JobStatusCount(JobStatus Status, int Count);
