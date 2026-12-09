- **Access:** Level 1 <!-- The level of an edit to this file: a draft brief is edited freely, but its pull request is Level 2 (CLAUDE.md, section 4, item 1). Once accepted, the copy is Level 2. This template itself is Level 2. -->
- **Last Updated:** <date> <!-- Template last updated: 2026-12-09 -->

# <NNN> — <Feature name>

- **Status:** draft <!-- draft, approved, built, transferred, or rejected -->
- **Size:** small, normal, or risky. <One sentence: why.> <!-- CLAUDE.md, section 2 -->
- **Changes data in Koha:** yes | no <!-- yes: part 5 is required -->

<!-- About three pages at most (docs/process.md, section 2). Write what a coder needs and nothing more. -->

## 1. Goal

<One or two sentences: "Staff can X, so that Y.">

## 2. What staff do and see

<Numbered steps, including what staff see when a step fails. The checker follows them in a browser, and tundx follows them at transfer.>

1. …

## 3. The API and the rules

<The routes, each with what its answers mean to staff. Fields and types are written only in `contracts/minioasis.openapi.json`, which this pull request changes too. The public error codes and the text staff see. The Koha operations used, each marked read or write. Which patron data is returned, and that none is logged.>

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken):

1. …

## 4. Decisions

<Each decision with who made it and why. For a decision about Koha, security, or a standard, the evidence (test Koha result, Koha 26.11 source, or the standard). What is deliberately left out. New packages, with the reason. Nothing may be left for tundx to decide.>

## 5. Failure and retry

<Only when the feature changes data in Koha; otherwise delete this part. What happens if Koha fails, times out, or stops half-way. Whether staff may repeat the action. What staff see, and what they should do.>

## Acceptance

<Added at transfer: tundx's report, or the recorded skip.>
