using System.ComponentModel;
using IdeaForgeMCP.Server.Application.Changes;
using ModelContextProtocol.Server;

namespace IdeaForgeMCP.Server.Tools;

[McpServerToolType]
public sealed class IdeaChangePreviewTools(IdeaChangePreviewWorkflow workflow)
{
    [McpServerTool(Name = "notion_preview_idea_create")]
    [Description("Creates and stores a 10-minute preview for a new idea. Returns a field-level diff, preview ID and hash. Does not write to Notion.")]
    public async Task<IdeaChangePreview> PreviewCreateIdea(
        [Description("The proposed user-editable fields for the new idea.")] IdeaDraft draft,
        CancellationToken cancellationToken = default) =>
        await workflow.PreviewCreateAsync(draft, cancellationToken);

    [McpServerTool(Name = "notion_preview_idea_update")]
    [Description("Retrieves the current idea from Notion and stores a 10-minute field-level preview of the proposed update. Does not write to Notion.")]
    public async Task<IdeaChangePreviewLookupResult> PreviewUpdateIdea(
        [Description("The Notion page ID of the existing idea.")] string pageId,
        [Description("The complete proposed user-editable state of the idea. Null or omitted optional fields are treated as cleared.")] IdeaDraft draft,
        CancellationToken cancellationToken = default)
    {
        var preview = await workflow.PreviewUpdateAsync(pageId, draft, cancellationToken);
        return preview is null
            ? new IdeaChangePreviewLookupResult(false, "No idea was found for the supplied Notion page ID.", null)
            : new IdeaChangePreviewLookupResult(true, "Preview created. No Notion content has been changed.", preview);
    }

    [McpServerTool(Name = "notion_confirm_idea_change")]
    [Description("Executes a stored preview after explicit user confirmation. Requires the exact preview ID and hash. A preview can be used only once; Notion writes are not automatically retried. If the result is ambiguous, check Notion manually before trying again.")]
    public Task<IdeaChangeConfirmationResult> ConfirmIdeaChange(
        [Description("The exact preview ID returned by the preview tool.")] Guid previewId,
        [Description("The exact preview hash returned by the preview tool.")] string previewHash,
        [Description("Must be true only after the user explicitly approves the displayed preview.")] bool userConfirmed,
        CancellationToken cancellationToken = default) =>
        workflow.ConfirmAsync(
            new ConfirmIdeaChangeRequest(previewId, previewHash, userConfirmed),
            cancellationToken);
}
