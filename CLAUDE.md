# CLAUDE.md

Guidance for Claude Code when working in this repository.

## What this project is

**LEXOR** is a strongly-typed *"pure interpreter"* teaching language for Senior
High School programming basics, created for a Programming Languages course. This
repo builds an **interpreter for LEXOR** with a small WinForms GUI (a code editor
+ a console output pane + a RUN button).

The authoritative language definition is `e:\Language Specification of LEXOR.pdf`
(3 pages). The grammar is transcribed in full under **LEXOR language reference**
below.

### Hard constraints (do not violate — they fail the assignment)
- The interpreter may be implemented in **any language EXCEPT Python and
  JavaScript** (stated explicitly at the end of the spec). Chosen language: **C#**.
- The grammar must be implemented as written. This is a course deliverable with a
  fixed rubric; deviating from the language constraint or the grammar fails it.

## Tech stack & build workflow

- **C# on .NET Framework 4.7.2, WinForms.** `LEXOR.csproj` is a **legacy,
  non-SDK** project.
- **`LangVersion` is 9.0** so we can use `record` / `init`-only properties.
- **`IsExternalInit.cs` shim is required.** .NET Framework 4.7.2's BCL lacks
  `System.Runtime.CompilerServices.IsExternalInit`, which the compiler needs for
  `init`/`record`. The empty shim in `IsExternalInit.cs` supplies it. Do not
  delete it.
- **Legacy csproj = NO file globbing.** Every new `.cs` file MUST be added as a
  `<Compile Include="...">` item in `LEXOR.csproj`, or the compiler never sees it.
- **Build in Visual Studio, NOT `dotnet build`.** The CLI fails on a pre-existing
  WinForms `.resx` error (`MSB3823`/`MSB3822`) unrelated to interpreter code.
  - To verify interpreter files (lexer/token/etc.) in isolation, compile them in a
    throwaway SDK-style `net472` project in the scratchpad — that path builds and
    runs clean without the WinForms baggage.

## Current progress

**Phase: rebuilding toward increment 2 (due 2026-10-17), one feature per
commit, on branch `2026-1017`. Still open: AND/OR/NOT and `SCAN`.**

On 2026-10-03 the full increment-1 build was cut back on purpose (commits
`e5c4ec9` "dumbed down parser and interpreter" and `7d3d4fa` "removed stuffs
unrelated to increment 1"). Since then the user has been adding features
back one commit at a time. **Some features of the original build are not in
the code right now**, so check the files before assuming a feature exists.

### Increment schedule (from the course slides — authoritative for scope)
Each increment is graded on its own deliverables, so build **only** what the
current increment lists.
- **Increment 2 — October 17, 2026:**
  1. Can recognize the unary operator. **DONE** (unary `+`/`-` in lexer, parser,
     interpreter — commits `33e05ed`, `25c85bc`).
  2. Should be able to read input data (`SCAN`). **TODO.**
  3. Should be able to perform arithmetic and logical operations. **PARTIAL.**
     - DONE: arithmetic `+ - * / %` and grouping `( )` (`e007db7`).
     - DONE: relational `> < >= <= == <>` (`89b3b5e`; its message says
       "added logical…", but it actually added the comparisons).
     - **PARTIAL: `AND` / `OR` / `NOT`.** Lexer DONE (`And`/`Or`/`Not` token
       types + reserved words). Still TODO: parse levels, evaluator,
       AstPrinter case.
- **Increment 3 — October 24, 2026:** can execute `IF` and `IF ELSE` control
  structures, including nested.
- **Increment 4 — November 7, 2026:** can execute `FOR` loop and `REPEAT WHEN`,
  including nested.

**Increment 1 scope:** program structure (`SCRIPT AREA` / `START SCRIPT` /
`END SCRIPT`), `DECLARE`, chained assignment, `PRINT` (with `&`, `$`, escapes),
and the expression grammar. **Excluded until their increment:** all control
flow — IF / ELSE IF / ELSE (increment 3), FOR / REPEAT WHEN (increment 4).
Don't add AST nodes, parser rules, or evaluator code for a later increment
until the user says so.

What is in the code now:
- `TokenType.cs` — literals (INT/FLOAT/CHAR/STRING), `Identifier`, keywords
  `SCRIPT AREA START END DECLARE INT FLOAT CHAR BOOL PRINT AND OR NOT`,
  `Assign`, arithmetic `+ - * / %`, the six comparison operators,
  `( ) , : & $`, `Escape`, `Unknown`, `EndOfLine`, `EndOfFile`. **Not yet:**
  `SCAN`, `IF`/`ELSE`/`FOR`/`REPEAT`/`WHEN`.
- `Token.cs` — immutable `record Token(TokenType Type, string Lexeme, object?
  Literal, int Line)` with a compact debug `ToString()`.
- `IsExternalInit.cs` — the `init`/`record` shim (see above).
- `Lexer.cs` — hand-written single-pass scanner → `List<Token>`. Handles `%%`
  comments (a single `%` is modulo), two-character operators by maximal munch
  (`==`, `<=`, `>=`, `<>`), escapes `[x]` (the lexeme is the unwrapped char),
  CHAR/STRING literals (accepts typographic quotes ‘ ’ “ ” too, since code gets
  pasted from the spec PDF), INT/FLOAT. It emits `EndOfLine` per statement line
  (blank and comment-only lines collapse) and always ends the last line with
  `EndOfLine` before `EndOfFile`. Unrecognized chars become `Unknown` tokens
  instead of throwing. Words missing from the reserved-word table (currently
  `SCAN`, `IF`, …) lex as `Identifier`. An INT literal too big for 4
  bytes is emitted as `IntLiteral` with a **null** `Literal`
  (`int.TryParse`). The parser reports it as `INT literal N is out of range.`,
  so the lexer still never throws.
- `Expressions.cs` — `abstract record Expression`: `LiteralExpression`,
  `VariableExpression`, `AssignmentExpression` (assignment is an expression so
  `x=y=4` nests from right to left), `UnaryExpression`,
  `ConcatenationExpression` (`&`), `BinaryExpression` (arithmetic +
  comparison), `GroupingExpression`. No `LogicalExpression` yet. The parser
  turns `$` and escapes into `LiteralExpression` text values. Operator nodes
  keep the whole `Token` so errors can report the line.
- `Statements.cs` — `abstract record Statement`: `DeclarationStatement`
  (+ `VariableDeclaration(Name, Initializer?)`), `ExpressionStatement`,
  `PrintStatement`; root `ScriptProgram(Declarations, Statements)`. It's named
  `ScriptProgram` because `Program` is taken by the WinForms entry class.
- `Parser.cs` — Helpers: a forward-only cursor (`Peek`, `Previous`,
  `IsAtEnd`, `Advance`), decision helpers (`Check`, `Match(params)`,
  `Consume`), and LEXOR helpers (`ConsumeEndOfLine`, and `ConsumeKeywordPair`
  to join two-word keywords). `ParseException(Token, message)` is formatted as
  `"Line N: …"`. Grammar rules: `Parse()` → `ParseDeclaration` /
  `ParseStatement` (PRINT or assignment; a bare non-assignment expression line
  is rejected; code after `END SCRIPT` is rejected) → the expression chain.
  **Current chain:** `ParseAssignment` → `ParseConcatenation` →
  `ParseComparison` → `ParseAdditive` → `ParseMultiplicative` → `ParseUnary`
  → `ParsePrimary`. (The target chain with the logical levels is under
  "Parser decisions" below.)
- `Interpreter.cs` — `Interpreter(TextWriter output).Execute(ScriptProgram)`
  walks the AST with C# 9 `switch` pattern matching (no visitor). It handles
  every statement and expression node above. `EvaluateBinary` sends the work
  to `IntegerArithmetic` / `FloatArithmetic` / `Compare`. `TryGetBool` already
  exists (BOOL assignment uses it), ready for the logical operators.
  `RuntimeException(Token, message)` is formatted as `"Line N: …"` and stops
  at the first error. Output written before the error stays in the writer.
- `AstPrinter.cs` — debug aid that renders the AST as a text tree. It covers
  every current node.
- `Form1.cs` / `Program.cs` — WinForms shell. `component_button_RUN_Click` runs
  lexer → parser → interpreter (output goes to `component_console` through a
  `StringWriter`). The `AstPrinter` → `component_box_tree` line is
  **commented out** ("for debugging only"). Errors go to `component_error_log`
  (a Details-view ListView with Type / Message columns, cleared each run;
  a clean run logs `OK` / `No error.`), not the console. A parse error clears
  the tree and console. A runtime error keeps anything already printed in the
  console.
- Tests (the user runs these personally, so don't run them unless asked):
  - `tests/increment1_test_cases.txt` — about 130 cases (expected output,
    parse errors, runtime errors). They all passed on the **original full
    build**, checked with a scratchpad harness (an SDK `net472` exe that
    compiles the interpreter files and parses this file; append `"\n"` to each
    code block so EOF line numbers match the editor). Cases that use
    AND/OR/NOT will fail until those are back.
  - `tests/increment1_progressive_test_cases.txt` — 212 cases that build up
    step by step: level 0 is the program frame, level 1 tests each of the six
    increment-1 goals alone (A DECLARE, B assignment, C PRINT formatting, D
    arithmetic, E relational, F logical), levels 2–6 test every combination
    of 2, 3, 4, 5 and all 6 goals, and level 7 tests reserved words (as names,
    and not capitalized). Each expectation is the exact console text,
    including the `Parse error:` / `Runtime error:` prefix. Goal F (logical)
    and its combinations wait on AND/OR/NOT.
  - `tests/increment1_simple_test_cases.txt` — 5 GOOD and 5 BAD short
    programs. For a BAD case, only the error kind and line number are fixed.

Interpreter decisions (all [PROPOSED] expectations in the test file were
adopted; keep them when extending):
- **Values are CLR objects:** INT→`int`, FLOAT→`float`, CHAR→`char`,
  BOOL→`bool`; text (string literals, `$`, escapes, `&` results)→`string`. No
  variable holds text. Variables live in one flat case-sensitive
  `Dictionary<string, Variable>` (type + value, where `null` = unset).
- **Assignment typing:** INT←INT only (a FLOAT is not truncated, it's an
  error); FLOAT←FLOAT or INT (widened); CHAR←CHAR; BOOL←bool or exactly
  `"TRUE"`/`"FALSE"` (case-sensitive). An assignment returns the stored value,
  for chains. The right side is evaluated first.
- **Declarations:** run left to right. Each initializer is evaluated *before*
  its own name exists (`a=b, b=1` → b not declared). A duplicate name is a
  runtime error. Reading an unset variable is an error, not a default.
- **Arithmetic:** numbers only. INT op INT → INT (`checked`; overflow is the
  error `INT overflow.`; `/` and `%` truncate toward zero). If a FLOAT is
  involved, the result is FLOAT. Division or modulo by zero is an error for both
  types.
- **Comparison:** number vs number (all six ops). CHAR vs CHAR (all six, by
  character code). BOOL vs BOOL and text vs text (`==`/`<>` only). Any other mix
  is an error.
- **Logic (not yet back in the code):** AND/OR/NOT need BOOLs, and a
  `"TRUE"`/`"FALSE"` string counts as one. AND/OR short-circuit.
- **Output:** PRINT adds no newline; only `$` does. BOOL prints `TRUE`/`FALSE`.
  Numbers use InvariantCulture, so a whole FLOAT prints `3`, not `3.0`. No
  leading space.

Next (increment 2, due 2026-10-17):
1. **AND / OR / NOT** (finishes item 3). Same design as the original build:
   `And`/`Or`/`Not` token types and reserved words in the lexer;
   `LogicalExpression(Left, Operator, Right)` for AND/OR; NOT builds a
   `UnaryExpression`; the parse levels `ParseOr` → `ParseAnd` → `ParseNot` go
   between `ParseConcatenation` and `ParseComparison`; the evaluator follows the
   "Logic" rule above (use `TryGetBool`); an `AstPrinter` case.
2. **`SCAN`.** Needs a `Scan` token type and reserved word, a `ScanStatement`
   (variable list) in `Statements.cs`, a parser rule for
   `SCAN: <var>[, <var>]*`, an interpreter case that reads comma-separated input
   and converts each value to the variable's declared type, and a way for the
   GUI to supply input (the interpreter currently only has an output
   `TextWriter`). Open decisions (proposed): input via a dialog; wrong type or
   wrong value count is a runtime error `Line N: …`. Add
   `tests/increment2_*.txt`.

Later, only when the user says so: increment 3 (2026-10-24) IF / ELSE IF /
ELSE, nested; increment 4 (2026-11-07) FOR and REPEAT WHEN, nested. Each needs
AST nodes, parser rules, and interpreter cases. Statements in blocks will need
to run in a loop/body context, but the variable scope stays flat (all DECLAREs
are at the top).

Parser decisions (keep them when extending the parser):
- **Stop at the first error.** No resynchronizing.
- **Declarations-first comes from structure:** a `while (Check(Declare))`
  loop, then the statements loop. A `DECLARE` that reaches `ParseStatement`
  is an error.
- **Assignment is parsed as an expression.** There is no two-token
  lookahead: parse the left side, and on `Match(Assign)` require it to be a
  `VariableExpression`, then recurse so `x=y=4` nests right to left.
- **Target precedence chain** (loosest → tightest), one method per level:
  `ParseAssignment` → `ParseConcatenation` (`&`) → `ParseOr` → `ParseAnd`
  → `ParseNot` → `ParseComparison` (all six relational ops, one level) →
  `ParseAdditive` → `ParseMultiplicative` → `ParseUnary` (`+`/`-`) →
  `ParsePrimary` (literals, variables, `( )`, `$`, escapes). `ParseOr` /
  `ParseAnd` / `ParseNot` are not in the code yet. The spec doesn't fix the
  levels for `&` and `NOT`; the user chose these:
  - `&` is loosest so that `"sum: " & a + b` concatenates the sum.
  - `NOT` sits between AND and comparison, so `NOT a < b` means
    `NOT (a < b)`. It builds a `UnaryExpression`.
- **EOF loop trap:** `Check` is false at `EndOfFile`, so block loops must be
  `while (!Check(End) && !IsAtEnd())`, or a missing `END` loops forever.

### Design notes already baked in
- **Two-word keyword phrases** (`SCRIPT AREA`, `START SCRIPT`, `END IF`,
  `REPEAT WHEN`, …) are emitted as **two separate tokens** by the lexer; the
  **parser** combines them, not the lexer.
- Word-form logical operators `AND`/`OR`/`NOT` get their own token types
  (when they are added back).
- `Literal` is populated **only** for the four literal token types (quotes
  stripped for CHAR/STRING); it is `null` for keywords, operators, identifiers.

## LEXOR language reference

Condensed from the spec. When implementing a feature, follow this exactly.

### Program structure
- Every program starts with `SCRIPT AREA`.
- All code goes between `START SCRIPT` and `END SCRIPT`.
- All `DECLARE` statements come **immediately** after `START SCRIPT` —
  declarations cannot appear anywhere else. Executable statements follow.
- One statement per line.
- Identifiers are **case-sensitive**; start with a letter or `_`, then letters,
  underscores, or digits.
- Reserved words are **ALL CAPS** and cannot be used as variable names.
- Comments start with `%%` and may appear anywhere.
- `$` = newline/carriage return. `&` = concatenator. `[ ]` = escape code
  (`[#]`→`#`, `[[]`→`[`, `[]]`→`]`).
- Chained assignment is allowed: `x=y=4`.

### Data types
- `INT` — whole number, 4 bytes.
- `FLOAT` — number with decimal part, 4 bytes.
- `CHAR` — single symbol, literal in single quotes, e.g. `'n'`.
- `BOOL` — literal `TRUE`/`FALSE`, assigned as a string `"TRUE"` / `"FALSE"`.
- Declaration forms:
  `DECLARE INT x, y, z=5` / `DECLARE CHAR a_1='n'` / `DECLARE BOOL t="TRUE"`.

### Operators (precedence high → low)
- Arithmetic: `( )`; then `*` `/` `%`; then `+` `-`.
- Comparison/relational: `>` `<` `>=` `<=` `==` `<>` (`<>` is not-equal).
- Logical (on BOOL exprs): `AND`, `OR`, `NOT`. Form: `<BOOL> <op> <BOOL>`.
- Unary: `+` (positive), `-` (negative).

### I/O statements
- `PRINT: <expr>` — writes formatted output; concatenate with `&`.
- `SCAN: <var>[, <var>]*` — user enters values separated by commas, e.g.
  `SCAN: x, y`.

### Control flow (each block body is wrapped in START/END keywords)
```
IF (<BOOL expr>)
START IF
  <statement> ...
END IF
```
- **IF-ELSE**: an `ELSE` after `END IF`, whose body is its own `START IF ... END IF`.
- **ELSE IF**: `ELSE IF (<BOOL expr>)` with its own `START IF ... END IF`,
  optionally ending in a final `ELSE`.
- **FOR**: `FOR (initialization, condition, update)` then `START FOR ... END FOR`.
- **REPEAT** (while-loop): `REPEAT WHEN (<BOOL expr>)` then
  `START REPEAT ... END REPEAT`.

### Verified worked examples (use as interpreter test cases)
1. `DECLARE INT x, y, z=5`; `DECLARE CHAR a_1='n'`; `DECLARE BOOL t="TRUE"`;
   `x=y=4`; `a_1='c'`; `PRINT: x & t & z & $ & a_1 & [#] & "last"`
   → `4TRUE5` ⏎ `c#last`.
2. `DECLARE INT xyz, abc=100`; `xyz = ((abc *5)/10 + 10) * -1`;
   `PRINT: [[] & xyz & []]` → `[-60]`.
3. `DECLARE INT a=100, b=200, c=300`; `DECLARE BOOL d="FALSE"`;
   `d = (a < b AND c <>200)`; `PRINT: d` → `TRUE`.

**Open ambiguity:** spec sample outputs show a leading space per line, but that
looks like PDF formatting rather than literal output. The interpreter prints
**no** leading space. Confirm against a reference implementation before
changing that.

## Conventions
- **Names are full words, never abbreviations** — `AssignmentExpression`, not
  `AssignExpr`; `Statement`, not `Stmt`. This applies to types, methods, and
  variables, so the code describes itself. (User requirement.)
- Keep interpreter code idiomatic C# and consistent with the existing
  file/comment style (the current files are heavily commented explaining *why*).
- Scope `#nullable enable` per-file (as `Token.cs` does) so the older WinForms
  code doesn't get flooded with nullable warnings.
- Prefer immutable `record`s for compiler data (tokens, AST nodes).
