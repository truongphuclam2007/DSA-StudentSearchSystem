# Removed functions

Six public functions were removed because **the app never calls them**. Only the tests did, and the tests now use functions that still exist. Behavior of the app is unchanged.

## What was removed

| File | Function | What it did | Why it could go |
|---|---|---|---|
| `Core/StudentHashTable.cs` | `Contains(mssv)` | `true` if the ID exists | The app uses `Find(mssv) != null`. Nothing called it, not even the tests. |
| `Core/StudentHashTable.cs` | `Items()` | All students, as `IEnumerable` | It was a wrapper around `ToArray()`, which is still there. |
| `Core/OrderStatisticAVL.cs` | `InOrder()` | Every student, lowest GPA first | The app only needs highest first (`InOrderDescending()`). |
| `Core/OrderStatisticAVL.cs` | `GetRank(GpaKey)` | A student's rank (1 = highest GPA), O(log n) | The redesigned UI no longer shows a rank column. |
| `Services/StudentService.cs` | `GetRank(mssv)` | The service wrapper for the tree's `GetRank` | Same reason. |
| `Services/CsvImport.cs` | `CsvParseResult.Deconstruct` (2 parts) | Allowed `var (incoming, skipped) = CsvImport.Parse(...)` | The app never deconstructs it. The record still has the 3-part `Deconstruct` that C# generates. |

**Kept on purpose:** `OrderStatisticAvl.IsBalanced()`. Only the tests use it, but the spec requires it, and it is how the tests check that the AVL tree stays balanced and its `Size`/`Height` are correct.

## How the tests were changed

All 595 tests still pass, and none were removed.

- `Tests/Seed.cs` has three new helpers:
  - `Seed.Ascending(tree)` replaces `InOrder()` (`FindRange(double.MinValue, double.MaxValue)`).
  - `Seed.Rank(tree, key)` replaces the tree's `GetRank`: a student's position in `InOrderDescending()`, or −1.
  - `Seed.Rank(service, mssv)` replaces the service's `GetRank`: a student's position in `ListAll("gpa")`, or −1.
- `t.Items().Count()` became `t.ToArray().Length`.
- `var (incoming, skipped) = CsvImport.Parse(...)` became `var (incoming, skipped, _) = ...`.
- `ListAllByGpaFollowsRank` now checks each position against `SelectKth`, so it doesn't compare the list with itself.
- The test `GetRank` was renamed `RankByGpa`.

## Trade-off

The old rank tests checked `GetRank`'s O(log n) calculation from subtree sizes. The rank tests now use list positions, so they no longer test that calculation. Subtree sizes are still checked through `SelectKth`, `CountInRange` and `IsBalanced`.

## Bringing GetRank back

If the UI needs a student's rank again (for example a "Rank" column), restore `GetRank` from git history (`git log -S "public int GetRank"`). Do not compute rank from list position in app code: that is O(n) per student.
