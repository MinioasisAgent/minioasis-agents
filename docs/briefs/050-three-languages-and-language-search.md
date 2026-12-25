- **Access:** Level 1
- **Last Updated:** 2026-12-25

# 050 — Three languages, and finding a title by its language

- **Status:** built
- **Size:** small. The feature changes no write to Koha: Add title and Edit title write the languages exactly as before and only accept fewer of them, and a mistake in the search shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Related briefs:** This brief changes brief 013 (the list of languages, part 3 and part 4), brief 032 (rule 2), and brief 025 (the advanced search, decision 5). "Find a title" (brief 023) uses the same advanced search.

## 1. Goal

Staff choose a title's languages from Chinese, English, and Malay only, and find titles by their language in the advanced search of the titles list.

## 2. What staff do and see

1. **Add title and Edit title.** The box "Languages" offers exactly three languages, in this order: Chinese, English, Malay. Everything else about the box stays as brief 032 describes.
2. **A title that already holds another language** (for example, a title saved on the test Koha before this brief) shows that language by its code on the title's page, as today for a language that is not in the list. Edit title keeps it until staff remove it, as brief 032, rule 2, already allows.
3. **The advanced search** of the titles list and of "Find a title" (brief 025, part 2, step 6) gains the choice box "Language" directly after Tag. It offers "Any" and the three languages. A title matches when one of its languages is the chosen language.
4. The simple search of the titles list does not search the language. Its field keeps the label "Title, author, ISBN, ISSN or barcode". Every other column, order, paging, message, and failure of the titles list stays as briefs 010 and 025 describe.

## 3. The API and the rules

No route changes. In the first commit of the build, the contract changes as brief 015, decision 6, describes:

- The description of `listLanguages` says that the answer is always the three languages of rule 1, in that order, and that the route no longer reads Koha. Its 502 and 503 answers are removed.
- `TitleAdvancedSearch` gains `languageId`, a string or `null`, after `tag`. Its description states rule 4.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 2 | 400 | `titles.invalid_language` | As brief 013 |
| Rule 4 | 400 | `titles.invalid_search` | As brief 025. The form never sends it. |

**Koha calls, all reads:** the search of the titles list (brief 010) gains a condition on `collection_volume` when `languageId` is filled (rule 4). The read of Koha's category `LANG` (`listAuthorisedValues`) is removed from `listLanguages`, `addTitle`, `updateTitle`, and `getTitle`. No patron data is involved.

**Koha setting (the maintainer, in the test Koha now and in the production Koha before the transfer):** in Administration, Koha to MARC mapping, default framework, `biblioitems.collectionvolume` is mapped to `041 $a`. With the mapping, Koha copies a title's language codes into the column `collection_volume`, joined with `" | "`, each time the title is saved. The build adds this row to `koha-config.md` and removes the row of the category `LANG`, which Minioasis no longer reads. It also removes the language from the item "Search by class mark, subject, language, and binding" of `docs/ROADMAP.md`.

**Rules the backend enforces** (each has a test):

1. The languages are fixed in Minioasis: `chi` "Chinese", `eng` "English", and `may` "Malay", in this order. `listLanguages` returns them without a call to Koha.
2. Brief 032, rule 2, changes: each code of `languageIds` is one of the three of rule 1 or, for `updateTitle`, one that the title holds now. Brief 032, rule 2, also says how many codes are allowed: at least one since 2026-12-25, and at most 10, with no code twice. A code that breaks the rule is refused with `titles.invalid_language`.
3. `getTitle` names a language by rule 1. A code outside the three keeps its code as its name, as brief 013 does now for a code without a name.
4. **The advanced search.** `languageId`, when it is filled, is one of the three codes of rule 1, or the search is refused with `titles.invalid_search`. A title matches when `collection_volume` contains that code.

**Test Koha check (`TS-013`):** the check creates a title with the languages Chinese and Malay. An advanced search with `languageId` `may` finds the title, and one with `eng` does not. The check deletes what it creates. While the test Koha lacks the mapping, the check says "not proven", as brief 032 did for tags.

## 4. Decisions

tundx asked on 2026-12-21 that the language list hold only Chinese, English, and Malay, and that the title search include the language. After the first build, tundx decided on 2026-12-21 that the simple search does not search the language (decision 5). The agent decided the rest.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-21. Evidence marked "Koha source" is from Koha's source at the tag `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. Minioasis holds the three languages itself (rule 1). | The maintainer deletes every other language from Koha's category `LANG`, as `koha-config.md` asks today. | Koha installs 487 languages (test Koha), and its administration page deletes them one at a time. Which languages the library catalogues is a library rule, and Minioasis holds the library's rules (`CLAUDE.md`, section 1). One Koha read leaves adding, editing, and showing a title. A fourth language later needs a small brief and a code change. |
| 2. The codes are `chi`, `eng`, and `may`. | Other codes, such as `zho` or `msa`. | They are the MARC 21 language codes, which brief 013 already writes into `041 $a`, and they are the values of Chinese, English, and Malay in Koha's category `LANG` (test Koha). Titles saved before this brief therefore keep their names. |
| 3. The languages are found through a mapping of `041 $a` to `biblioitems.collectionvolume`. | Koha's catalogue search engine, which brief 025, decision 5, left on `docs/ROADMAP.md`. | Koha's REST API cannot filter the MARC record, but it filters every column of a title (brief 032, decision 4, does the same for tags). The column is not mapped in Koha's default MARC 21 framework, and it holds long text (Koha source: `marc21_framework_DEFAULT.yml`, `kohastructure.sql`). It is empty on every title, and a `-like` filter on it answers 200 (test Koha). Koha joins every `$a` of the field with `" | "` (Koha source: `TransformMarcToKoha` in `C4/Biblio.pm`). The column `volume_description`, which looks free, is mapped to `362 $a` by default. A title saved before the mapping is found only after it is saved again; the old system's titles are migrated after the mapping, so this concerns only the test Koha. |
| 4. The condition is "contains the code" (`-like`). | A regular expression that matches a whole code between separators, as for tags. | The column holds only language codes, and none of the three codes contains another, so "contains" cannot match a wrong language. |
| 5. The language is searched only in the advanced search. | The simple search also matching a word against the language's name, as the first build did. | tundx's decision. A word matched every language whose name contains it, so a short word such as "ng", "li", "ma", or "eng", which are also common surnames, listed every title of a language. The simple search therefore stays as briefs 010, 041, and 048 describe. |
| 6. "Language" in the advanced search is a choice box with one language. | A text box, as for Publisher, or a choice of several languages. | Material type already uses a choice box for a short fixed list. Most titles have one language, so one choice is enough. |

**Not included:** names of the languages in Chinese or Malay, such as "华文"; a language column in the titles list; search by class mark, subject, or binding, which stays on `docs/ROADMAP.md`.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
