# LEXOR Interpreter

Runs programs written in LEXOR, a small, strongly typed language for teaching senior high school students the basics of programming. Written in C#, in a WinForms window with a code editor, a console, an input box for `SCAN` and an error log.

![LEXOR running FizzBuzz: the program in the editor, 1 to 15 with Fizz, Buzz and FizzBuzz in the console, OK in the error log and the parse tree along the bottom](docs/readme/fizzbuzz.webp)

For Programming Languages in my master's, our class was handed a three-page spec for LEXOR (`Language Specification of LEXOR.pdf`) and asked to build an interpreter for it, in any language except Python or JavaScript. It was built in four increments over the semester, each graded on its own:

| Increment | Added |
| --- | --- |
| 1 | Program structure, `DECLARE`, chained assignment (`x=y=4`), `PRINT` with `&`, `$` and escapes |
| 2 | Unary `+` and `-`, `SCAN`, arithmetic and logical operators |
| 3 | `IF`, `ELSE IF` and `ELSE`, including nested |
| 4 | `FOR` and `REPEAT WHEN`, including nested |

## The language

A program lives between `START SCRIPT` and `END SCRIPT`, with every `DECLARE` at the top:

```
SCRIPT AREA
START SCRIPT
DECLARE INT x, y, z=5
DECLARE CHAR a_1='n'
DECLARE BOOL t="TRUE"
x=y=4
a_1='c'
%% this is a comment
PRINT: x & t & z & $ & a_1 & [#] & "last"
END SCRIPT
```

prints

```
4TRUE5
c#last
```

- Four types: `INT`, `FLOAT`, `CHAR` and `BOOL` (assigned as `"TRUE"` or `"FALSE"`)
- Arithmetic `+ - * / %` with `( )`, unary `+` and `-`, comparisons `> < >= <= == <>`, and `AND`, `OR`, `NOT`
- `PRINT:` joins values with `&`; `$` is a new line and `[ ]` escapes a symbol. `SCAN: x, y` reads comma-separated values
- `IF` / `ELSE IF` / `ELSE`, `FOR (init, condition, update)` and `REPEAT WHEN (condition)`, each body in its own `START` … `END` block, nested as deep as you like

`grammar.txt` has the full grammar as the parser implements it.

## How it works

```
source text --Lexer--> tokens --Parser--> syntax tree --Interpreter--> output
```

The lexer reads the source one character at a time and groups it into tokens. A recursive descent parser checks the tokens against the grammar and builds a syntax tree, with one method per level of operator precedence, so multiplication ends up deeper in the tree than addition and runs first. The interpreter then walks the tree. It runs on a background thread, so a `SCAN` can wait for the input box without freezing the window.

Types are strict: an `INT` only takes an `INT`, a `FLOAT` takes either, and `INT` overflow, dividing by zero or reading a variable with no value yet is an error. `AND` and `OR` short-circuit. Any loop is stopped after 1,000 passes, so one that never ends reports an error instead of hanging.

Every error names its line, whether the parser catches it before anything runs or it turns up mid-run:

| Bad input | Parse error | Loop limit |
| --- | --- | --- |
| ![A SCAN given abc for an INT, stopped by a runtime error on line 6](docs/readme/input-error.webp) | ![A FOR and a REPEAT WHEN closed in the wrong order, rejected with a parse error on line 9, Expected END REPEAT](docs/readme/parse-error.webp) | ![A REPEAT WHEN loop that never moves its counter, stopped by a runtime error on line 4 after 1,000 passes](docs/readme/loop-limit.webp) |

## Tests

About 500 test cases, written as I went, covering programs that should run and programs that should be turned away. Each has the code to paste into the editor, the input for any `SCAN`, and the exact console text or error expected.

| File | Cases | Covers |
| --- | --- | --- |
| `increment1_simple_test_cases.txt` | 10 | Five programs that should run, five that shouldn't |
| `increment1_test_cases.txt` | ~130 | Increment 1 and the full expression grammar |
| `increment1_progressive_test_cases.txt` | ~210 | Each increment 1 feature alone, then every combination of two, three and more |
| `increment3_test_cases.txt` | ~80 | `IF` / `ELSE IF` / `ELSE`, nesting, parse and runtime errors |
| `increment4_test_cases.txt` | ~80 | `FOR` and `REPEAT WHEN`, nesting, the 1,000-pass limit |

## Layout

```
LEXOR.slnx, LEXOR.csproj   Visual Studio solution and project (C# 9, .NET Framework 4.7.2)
Form1.cs                   the window: editor, console, SCAN input, error log, parse tree panel
Lexer.cs                   source text -> tokens (Token.cs, TokenType.cs)
Parser.cs                  tokens -> syntax tree
Statements.cs              syntax tree node types for statements
Expressions.cs             syntax tree node types for expressions
Interpreter.cs             runs the syntax tree
AstPrinter.cs              prints the syntax tree for the bottom panel
CodeEditorPasteHandler.cs  keeps line breaks and tabs when code is pasted in
IsExternalInit.cs          lets C# 9 records compile on .NET Framework
grammar.txt                the grammar as the parser implements it
Language Specification of LEXOR.pdf   the spec we were given
presentation_study_guide.txt          my notes for presenting the code in class
tests/                     test cases for each increment
docs/readme/               images used in this README
```

## Run

Open `LEXOR.slnx` in Visual Studio (with the *.NET desktop development* workload and .NET Framework 4.7.2) and press **Start**. Paste a program into the editor and press **RUN**. When a program reaches a `SCAN`, type the values into the box under the console, separated by commas, and press Enter.

Build in Visual Studio rather than with `dotnet build`, which stops on a WinForms resource error unrelated to the interpreter.
