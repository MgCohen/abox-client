---
docType: guide
source: spike/hosted/doc-render/README.md
---

## Summary
<!-- id: 1 -->

How to extend the doc-render spike: adding a render for a new block type, and arming a live
preview so a reviewer can click through the running app. Each procedure below is self-contained —
start from whichever matches your task.

## Procedures

### Adding a block render
<!-- id: 2 -->
context: The server catalog defines a block type that has no render yet, so it currently degrades to the UnknownBlock fallback.
outcome: The block renders through the live BlockRegistry dispatch; run the app and see it on the /gallery page.
#### 1. Create the component
Add `Blocks/FooBlock.razor` with `@inherits BlockBase`, delegating to `ProseLayout` or
`CollectionLayout` (or bespoke markup). Pass `Type="@Block.Type"` so it picks up per-type styling.
#### 2. Register the type
Add `["foo"] = typeof(FooBlock)` to `Rendering/BlockRegistry.cs` — the one place a type binds to a render.
#### 3. Give it a visual identity
Condition: only if you want a distinct accent and icon.
Add one `[data-type="foo"]` palette line and one icon line in `wwwroot/css/app.css`.
#### 4. Exercise it
Add a fixture in `Demo/Fixtures.cs` and surface it in `Pages/Gallery.razor`.

### Arming a live preview
<!-- id: 3 -->
context: Your branch has an open PR and you want a shareable, always-current running build.
outcome: A preview URL is posted on the PR and refreshes on every push; remove the label to tear it down.
#### 1. Add the preview label
Set the `preview:demo` label on the PR (GitHub MCP `issue_write` or `gh pr edit --add-label`) — the demo host carries every hosted spike, this one included.
#### 2. Push a commit
CI builds and deploys the demo, then comments the `*.abox-previews.pages.dev` URL on the PR.

## Open Questions

### Should procedures ever nest sub-procedures?
<!-- id: 4 -->
lean: No — keep the menu flat; a sub-procedure is just another top-level procedure.

Steps already nest one level under a procedure. A second level of nesting would complicate both the
parser and the reader's mental model for little gain.
