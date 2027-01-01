using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdeaForgeMCP.Server.Domain.Ideas;

namespace IdeaForgeMCP.Server.Application.Changes;

/// <summary>
/// Builds deterministic field-level previews without performing I/O or changing
/// the supplied idea objects.
/// </summary>
public static class IdeaChangePreviewBuilder
{
    private static readonly TimeSpan MaximumLifetime = TimeSpan.FromMinutes(30);

    public static IdeaChangePreview Build(
        IdeaChangeProposal proposal,
        DateTimeOffset now,
        TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(proposal.Proposed);

        if (lifetime <= TimeSpan.Zero || lifetime > MaximumLifetime)
        {
            throw new ArgumentOutOfRangeException(
                nameof(lifetime),
                $"Preview lifetime must be greater than zero and no more than {MaximumLifetime.TotalMinutes} minutes.");
        }

        if (!Enum.IsDefined(proposal.Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(proposal), "The idea change kind is not supported.");
        }

        if (proposal.Kind == IdeaChangeKind.Create && proposal.Current is not null)
        {
            throw new ArgumentException("A create preview cannot include a current idea.", nameof(proposal));
        }

        if (proposal.Kind == IdeaChangeKind.Update && proposal.Current is null)
        {
            throw new ArgumentException("An update preview requires the current idea.", nameof(proposal));
        }

        if (proposal.Kind == IdeaChangeKind.Update &&
            !string.Equals(
                proposal.Current!.NotionPageId,
                proposal.Proposed.NotionPageId,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "The current and proposed ideas must refer to the same Notion page.",
                nameof(proposal));
        }

        if (string.IsNullOrWhiteSpace(proposal.Proposed.Title))
        {
            throw new ArgumentException("An idea title is required.", nameof(proposal));
        }

        var changes = BuildChanges(proposal).ToArray();
        if (changes.Length == 0)
        {
            throw new ArgumentException("The proposal contains no user-editable changes.", nameof(proposal));
        }

        var previewId = Guid.NewGuid();
        var hash = CalculateHash(proposal.Kind, proposal.Current?.NotionPageId, changes);

        return new IdeaChangePreview(
            previewId,
            proposal.Kind,
            proposal.Kind == IdeaChangeKind.Update ? proposal.Current!.NotionPageId : null,
            hash,
            now,
            now.Add(lifetime),
            Array.AsReadOnly(changes));
    }

    private static IEnumerable<IdeaFieldChange> BuildChanges(IdeaChangeProposal proposal)
    {
        var before = proposal.Current;
        var after = proposal.Proposed;

        foreach (var (name, oldValue, newValue) in new[]
        {
            ("Title", before?.Title, after.Title),
            ("Problem", before?.Problem, after.Problem),
            ("TargetUser", before?.TargetUser, after.TargetUser),
            ("ProposedSolution", before?.ProposedSolution, after.ProposedSolution),
            ("ValueProposition", before?.ValueProposition, after.ValueProposition),
            ("MvpScope", before?.MvpScope, after.MvpScope),
            ("Risks", before?.Risks, after.Risks),
            ("Assumptions", before?.Assumptions, after.Assumptions),
            ("OpenQuestions", before?.OpenQuestions, after.OpenQuestions),
            ("EffortEstimate", before?.EffortEstimate, after.EffortEstimate),
            ("Differentiation", before?.Differentiation, after.Differentiation),
            ("Urgency", before?.Urgency, after.Urgency),
            ("ValidationStatus", before?.ValidationStatus, after.ValidationStatus),
            ("LifecycleStatus", before?.LifecycleStatus, after.LifecycleStatus),
            ("Categories", FormatCategories(before?.Categories), FormatCategories(after.Categories)),
            ("SourceAssistant", before?.SourceAssistant, after.SourceAssistant),
            ("SourceConversation", before?.SourceConversation?.ToString(), after.SourceConversation?.ToString()),
            ("ProvenanceNotes", before?.ProvenanceNotes, after.ProvenanceNotes),
            ("UserDecision", before?.UserDecision, after.UserDecision)
        })
        {
            if (proposal.Kind == IdeaChangeKind.Create)
            {
                if (newValue is not null)
                {
                    yield return new IdeaFieldChange(name, null, newValue);
                }
            }
            else if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
            {
                yield return new IdeaFieldChange(name, oldValue, newValue);
            }
        }
    }

    private static string? FormatCategories(IReadOnlyList<string>? categories) =>
        categories is null || categories.Count == 0
            ? null
            : JsonSerializer.Serialize(categories);

    private static string CalculateHash(
        IdeaChangeKind kind,
        string? targetPageId,
        IReadOnlyList<IdeaFieldChange> changes)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            Kind = kind.ToString(),
            TargetPageId = targetPageId,
            Changes = changes.Select(change => new
            {
                change.FieldName,
                change.Before,
                change.After
            })
        });

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
