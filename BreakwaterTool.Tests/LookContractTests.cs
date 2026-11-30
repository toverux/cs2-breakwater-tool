using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Styles;
using Xunit;

namespace BreakwaterTool.Tests;

/// <summary>
/// What the panel and the source locale must hold for each style, control, and option the C# side
/// declares: the two sides share ids that no compiler checks.
/// </summary>
public sealed class LookContractTests {
  private const string StyleKeys = "BreakwaterTool.Style.";

  private static readonly string Bindings = LookContractTests.Read(
    "BreakwaterTool/UI/src/utils/bindings/breakwater-tool.ts"
  );

  private static readonly string ChoiceRow = LookContractTests.Read(
    "BreakwaterTool/UI/src/breakwater-tool/choice-row.tsx"
  );

  private static readonly string Locale = LookContractTests.Read(
    "BreakwaterTool/Locales/en-US.json"
  );

  /// <summary>
  /// The locale keys the panel reads for the styles: a name and a description for each style, each
  /// control, and each option of a choice.
  /// </summary>
  private static IEnumerable<string> Expected =>
    BreakwaterStyles.All.SelectMany(static style => (string[]) [
        $"NAME[{style.Id}]",
        $"DESCRIPTION[{style.Id}]",
        .. style.Controls.SelectMany(control => (string[]) [
            $"CONTROL[{style.Id}][{control.Id}]",
            $"CONTROL_DESCRIPTION[{style.Id}][{control.Id}]",
            .. control.Options.SelectMany(option => (string[]) [
                $"CONTROL_VALUE[{style.Id}][{control.Id}][{option.Id}]",
                $"CONTROL_VALUE_DESCRIPTION[{style.Id}][{control.Id}][{option.Id}]"
              ]
            )
          ]
        )
      ]
    );

  [Fact]
  public void SourceLocale_NamesAndDescribesEachStyleControlAndOption_AndNoOther() {
    var held = Regex.Matches(
        LookContractTests.Locale,
        $"\"{Regex.Escape(LookContractTests.StyleKeys)}([^\"]+)\":"
      )
      .Select(static match => match.Groups[1].Value);

    // A key left behind by a control a style dropped would be translated for nothing.
    Assert.Equal(LookContractTests.Expected.Order(), held.Order());
  }

  [Fact]
  public void ChoiceRow_HoldsAnIconForEachOptionOfEachChoice_AndNoOther() {
    var options = BreakwaterStyles.All.SelectMany(static style =>
      style.Controls.SelectMany(control =>
        control.Options.Select(option => $"{style.Id}/{control.Id}/{option.Id}")
      )
    );

    var icons = Regex.Matches(
        LookContractTests.ChoiceRow,
        @"^\s+'(\w+/\w+/\w+)': \w+,?$",
        RegexOptions.Multiline
      )
      .Select(static match => match.Groups[1].Value);

    Assert.Equal(options.Order(), icons.Order());
  }

  [Fact]
  public void ControlUnit_InTheUI_ListsTheUnits() {
    var union = Regex.Match(
      LookContractTests.Bindings,
      @"export type ControlUnit =(?<members>(\s*\|? ?'\w+')+);"
    );

    Assert.True(union.Success);

    Assert.Equal(
      Enum.GetNames<ControlUnit>(),
      Regex.Matches(union.Groups["members"].Value, @"'(\w+)'").Select(static m => m.Groups[1].Value)
    );
  }

  [Theory]
  [InlineData(BreakwaterToolSystem.SetToeLabel)]
  [InlineData(BreakwaterToolSystem.RemoveToeLabel)]
  public void SourceLocale_NamesEachLabelOfTheHintsBar(string label) =>
    Assert.Contains($"\"Common.ACTION[{label}]\"", LookContractTests.Locale);

  private static string Read(string path, [CallerFilePath] string source = "") =>
    File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "..", path));
}
