# Spec Delta

## MODIFIED Requirements

### Requirement: Bounded live window and commit horizon
The library SHALL maintain a live, re-renderable window no taller than `terminalRows − fixedRegionHeight`; content above that window SHALL be committed (frozen, write-once) into native scrollback and never rewritten.

#### Scenario: Overflow commits the top
- **WHEN** appended content would make the live window exceed its maximum height
- **THEN** the topmost live lines are emitted into native scrollback and frozen

#### Scenario: Frozen content is never rewritten
- **WHEN** a line has been committed past the horizon
- **THEN** the library issues no further writes that target that line

#### Scenario: Overflow stops at an open live block
- **WHEN** the live window overflows and a live block that has not been committed is in the live list
- **THEN** only line-objects in front of that live block are committed, and the live block and everything after it stay live, unless the pressure valve applies

## ADDED Requirements

### Requirement: Oversized live block shows its newest rows
WHEN the live content that cannot be committed is taller than the live window, the library SHALL show the bottom-most rows that fit and SHALL keep the clipped rows as part of the live block rather than emitting or discarding them.

#### Scenario: Streaming past the window height
- **WHEN** text appended to an open live block makes it taller than the live window
- **THEN** the live window is full and shows the block's most recently appended rows

#### Scenario: Zero-height live window
- **WHEN** the live window height is zero and a live block is open
- **THEN** the live window shows no rows and the block's content is retained

### Requirement: Live block updates survive overflow
A live block SHALL keep accepting `AppendText`, `SetContent` and `Commit` after it has grown taller than the live window, and those updates SHALL be painted.

#### Scenario: Append after overflow is visible
- **WHEN** a live block has overflowed the live window and more text is appended to it
- **THEN** the appended text appears at the bottom of the live window

#### Scenario: Replace after overflow
- **WHEN** a live block has overflowed the live window and its content is replaced
- **THEN** the live window shows the newest rows of the replacement content

### Requirement: Committing an oversized live block emits it whole
WHEN a live block taller than the live window is committed, its complete final rendered content SHALL flow into native scrollback exactly once, in order, after anything committed before it.

#### Scenario: No rows lost or duplicated
- **WHEN** a live block that had overflowed the live window is committed
- **THEN** native scrollback receives every row of its final content exactly once, including rows that were never visible in the live window

#### Scenario: Replacement is what commits
- **WHEN** an overflowed live block's content is replaced and the block is then committed
- **THEN** the replacement content, not the appended text, is what flows into native scrollback

### Requirement: Content behind an open live block forces it to commit
WHEN the rows of the line-objects after an open live block are at least one row and at least the live window height, the library SHALL commit that live block with its current content, as if its consumer had called `Commit`, so later output can reach native scrollback.

#### Scenario: Abandoned block is pushed out
- **WHEN** a live block is never committed and lines appended after it fill the live window
- **THEN** the live block's content flows into native scrollback, followed in order by the lines that overflow

#### Scenario: Handle is inert after a forced commit
- **WHEN** a live block has been committed by the pressure valve and its consumer then calls `AppendText`, `SetContent` or `Commit`
- **THEN** the call has no effect

#### Scenario: Small trailing content does not force a commit
- **WHEN** an open live block has fewer rows behind it than the live window height
- **THEN** the live block stays open

### Requirement: Beginning a live block commits earlier open blocks
WHEN a new live block is begun, the library SHALL commit every earlier live block that is still open, with its current content, as if its consumer had called `Commit`.

#### Scenario: Error then next reply
- **WHEN** a live block is left open and the consumer begins a new live block
- **THEN** the earlier block is committed before the new block and its later handle calls have no effect

### Requirement: Appended newlines break lines
`AppendText` SHALL treat `\n` and `\r\n` in appended text as line breaks, rendering the text between breaks as separate lines that each wrap independently. Other control characters SHALL remain sanitized as for any segment text.

#### Scenario: Newline starts a new row
- **WHEN** `"first\nsecond"` is appended to a live block
- **THEN** `first` and `second` render on separate rows

#### Scenario: Break split across appends
- **WHEN** `"first"`, `"\n"` and `"second"` are appended in three calls
- **THEN** the block renders the same rows as a single `"first\nsecond"` append

#### Scenario: CRLF is one break
- **WHEN** `"first\r\nsecond"` is appended
- **THEN** it renders as two rows with no blank row between them
