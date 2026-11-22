using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Eden.Gameplay.Skills;
using Eden.Modding.Tools.Core;

namespace Eden.Modding.Tools;

public static class SkillEditorPanel
{
    public const string FixedMode = "Fixed bonus once learned";
    public const string PerLevelMode = "Bonus per skill level";

    public static string Preview(SkillBonusValue bonus) =>
        string.Join("   ", Enumerable.Range(1, 5).Select(level => $"Level {level}: {bonus.Preview(level)}"));

    private sealed record Choice(int Id, string Name)
    {
        public override string ToString() => Name;
    }

    public static Control Build(SkillForm form, ModProject project, bool editable, Action changed)
    {
        var options = project.Reference.Choices;
        StackPanel root = new() { Spacing = 12 };
        StackPanel identity = new() { Spacing = 10 };
        identity.Children.Add(
            Text(
                "Name",
                form.Name,
                value =>
                {
                    form.Name = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Text(
                "Description",
                form.Description,
                value =>
                {
                    form.Description = value;
                    changed();
                },
                true
            )
        );
        identity.Children.Add(
            Pick(
                "Skill group",
                options.Groups,
                form.GroupId,
                value =>
                {
                    form.GroupId = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Number(
                "Training multiplier (rank)",
                form.Rank,
                value =>
                {
                    form.Rank = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            new TextBlock
            {
                Classes = { "muted" },
                Text = "Rank changes SP required; bonus mode controls bonus strength.",
                TextWrapping = TextWrapping.Wrap,
            }
        );
        SkillEditorOption[] learning =
        [
            new(164, "Charisma"),
            new(165, "Intelligence"),
            new(166, "Memory"),
            new(167, "Perception"),
            new(168, "Willpower"),
        ];
        identity.Children.Add(
            Pick(
                "Primary learning attribute",
                learning,
                form.PrimaryAttribute,
                value =>
                {
                    form.PrimaryAttribute = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Pick(
                "Secondary learning attribute",
                learning,
                form.SecondaryAttribute,
                value =>
                {
                    form.SecondaryAttribute = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Number(
                "Skillbook base price (ISK)",
                form.BasePrice,
                value =>
                {
                    form.BasePrice = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Check(
                "Published",
                form.Published,
                value =>
                {
                    form.Published = value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Pick(
                "Icon",
                [new(0, "None"), .. options.Icons],
                form.IconId ?? 0,
                value =>
                {
                    form.IconId = value == 0 ? null : value;
                    changed();
                }
            )
        );
        identity.Children.Add(
            Pick(
                "Market group",
                [new(0, "None"), .. options.MarketGroups],
                form.MarketGroupId ?? 0,
                value =>
                {
                    form.MarketGroupId = value == 0 ? null : value;
                    changed();
                }
            )
        );
        root.Children.Add(
            new Expander
            {
                Header = "Identity & training",
                Content = identity,
                IsExpanded = true,
            }
        );

        root.Children.Add(Bonuses(form, options, editable, changed));

        StackPanel requirements = new() { Spacing = 10 };
        var skillOptions = project
            .Snapshot()
            .Skills.Where(value => !value.Deleted)
            .Select(value => new SkillEditorOption(value.Definition.TypeId, value.Definition.Name))
            .ToArray();
        StackPanel rows = new() { Spacing = 10 };
        void Refresh()
        {
            rows.Children.Clear();
            foreach (var input in form.Prerequisites.ToArray())
            {
                StackPanel row = new() { Spacing = 6 };
                row.Children.Add(
                    Pick(
                        "Required skill",
                        skillOptions,
                        input.TypeId,
                        value =>
                        {
                            input.TypeId = value;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Number(
                        "Required level (1–5)",
                        input.Level,
                        value =>
                        {
                            input.Level = (int)value;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Button(
                        "Remove prerequisite",
                        () =>
                        {
                            form.Prerequisites.Remove(input);
                            changed();
                            Refresh();
                        }
                    )
                );
                rows.Children.Add(row);
            }
        }
        Refresh();
        requirements.Children.Add(rows);
        requirements.Children.Add(
            Button(
                "Add prerequisite",
                () =>
                {
                    if (form.Prerequisites.Count < 6)
                    {
                        form.Prerequisites.Add(new() { TypeId = skillOptions.First().Id });
                        changed();
                        Refresh();
                    }
                }
            )
        );
        foreach (var alpha in form.AlphaLimits)
        {
            string race = alpha.RaceId switch
            {
                1 => "Caldari",
                2 => "Minmatar",
                4 => "Amarr",
                8 => "Gallente",
                _ => "Unknown",
            };
            requirements.Children.Add(
                Number(
                    race + " Alpha level limit (0–5)",
                    alpha.Level,
                    value =>
                    {
                        alpha.Level = (int)value;
                        changed();
                    }
                )
            );
        }
        requirements.Children.Add(
            new TextBlock
            {
                Classes = { "muted" },
                Text = "An Alpha limit of zero requires Omega.",
                TextWrapping = TextWrapping.Wrap,
            }
        );
        root.Children.Add(
            new Expander
            {
                Header = "Requirements & access",
                Content = requirements,
                IsExpanded = true,
            }
        );
        return root;
    }

    private static Control Bonuses(SkillForm form, SkillEditorChoices options, bool editable, Action changed)
    {
        StackPanel container = new() { Spacing = 12 };
        container.Children.Add(new TextBlock { Text = "Bonuses", Classes = { "heading" } });
        container.Children.Add(
            new TextBlock
            {
                Classes = { "muted" },
                Text =
                    "Fixed bonus once learned: the same strength at every trained level. "
                    + "Bonus per skill level: strength increases with level.",
                TextWrapping = TextWrapping.Wrap,
            }
        );
        if (!editable)
        {
            container.Children.Add(
                new TextBlock
                {
                    Classes = { "muted" },
                    Text = "This original skill has a dedicated gameplay calculation. Its bonus rules are read-only.",
                    TextWrapping = TextWrapping.Wrap,
                }
            );
        }
        StackPanel bonuses = new() { Spacing = 12, IsEnabled = editable };
        var templates = SkillBonusBuilder.Templates(options);
        void Refresh()
        {
            bonuses.Children.Clear();
            foreach (var bonus in SkillBonusBuilder.Read(form, options, templates))
            {
                StackPanel card = new() { Spacing = 8 };
                card.Children.Add(
                    new TextBlock
                    {
                        Text = bonus.Template.Name + " — " + bonus.Template.Target,
                        FontWeight = FontWeight.SemiBold,
                        TextWrapping = TextWrapping.Wrap,
                    }
                );
                TextBlock preview = new()
                {
                    Classes = { "muted" },
                    Text = Preview(bonus),
                    TextWrapping = TextWrapping.Wrap,
                };
                card.Children.Add(
                    Check(
                        "Decrease instead of increase",
                        bonus.Decrease,
                        value =>
                        {
                            bonus.Decrease = value;
                            changed();
                            preview.Text = Preview(bonus);
                        }
                    )
                );
                card.Children.Add(
                    Number(
                        "Amount " + (bonus.Template.Percent ? "(%)" : bonus.Template.Unit),
                        bonus.Amount,
                        value =>
                        {
                            bonus.Amount = value;
                            changed();
                            preview.Text = Preview(bonus);
                        }
                    )
                );
                ComboBox mode = new()
                {
                    ItemsSource = new[] { FixedMode, PerLevelMode },
                    SelectedIndex = bonus.PerLevel ? 1 : 0,
                    IsEnabled = bonus.Template.CanScale && !bonus.Template.InlineScaling,
                };
                mode.SelectionChanged += (_, _) =>
                {
                    SkillBonusBuilder.SetScaling(bonus, mode.SelectedIndex == 1);
                    changed();
                    preview.Text = Preview(bonus);
                };
                card.Children.Add(mode);
                card.Children.Add(preview);
                card.Children.Add(
                    Button(
                        "Remove bonus",
                        () =>
                        {
                            SkillBonusBuilder.Remove(bonus);
                            changed();
                            Refresh();
                        }
                    )
                );
                bonuses.Children.Add(
                    new Border
                    {
                        Classes = { "panel" },
                        Child = card,
                        Padding = new Thickness(14),
                    }
                );
            }
        }
        Refresh();
        container.Children.Add(bonuses);
        StackPanel builder = new() { Spacing = 8, IsEnabled = editable };
        builder.Children.Add(new TextBlock { Text = "Build a bonus", FontSize = 18 });
        TextBox search = new() { PlaceholderText = "Find a stat: velocity, damage, cargo, mining…" };
        ComboBox stat = new() { PlaceholderText = "What changes", HorizontalAlignment = HorizontalAlignment.Stretch };
        ComboBox target = new() { PlaceholderText = "Applies to", HorizontalAlignment = HorizontalAlignment.Stretch };
        ComboBox basis = new() { ItemsSource = new[] { FixedMode, PerLevelMode }, SelectedIndex = 1 };
        CheckBox decrease = new() { Content = "Decrease instead of increase" };
        TextBox amount = new() { Text = "25", PlaceholderText = "Amount" };
        TextBlock summary = new() { TextWrapping = TextWrapping.Wrap };
        TextBlock error = new() { Foreground = Brushes.Salmon, TextWrapping = TextWrapping.Wrap };
        var statNames = templates.GroupBy(value => value.StatKey).Select(group => group.First()).ToArray();
        SkillBonusTemplate? Candidate() =>
            stat.SelectedItem is Choice choice && target.SelectedItem is string scope
                ? templates.FirstOrDefault(value => value.StatKey == statNames[choice.Id].StatKey && value.Target == scope)
                : null;
        void UpdateSummary()
        {
            if (
                Candidate() is not { } candidate
                || !double.TryParse(amount.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            )
            {
                summary.Text = "Choose a stat, target, amount and bonus mode.";
                return;
            }
            double signed = decrease.IsChecked == true ? -value : value;
            summary.Text =
                basis.SelectedIndex == 1
                    ? $"{PerLevelMode}: {signed:+0.##;-0.##;0} per level; level I {signed}, level V {signed * 5}."
                    : $"{FixedMode}: {signed:+0.##;-0.##;0} at every level I–V.";
            basis.IsEnabled = candidate.CanScale && !candidate.InlineScaling;
        }
        void Filter()
        {
            string query = search.Text ?? "";
            stat.ItemsSource = statNames
                .Select((value, index) => new Choice(index, value.StatName))
                .Where(value =>
                    query
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .All(word => value.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
                )
                .ToArray();
        }
        search.TextChanged += (_, _) => Filter();
        stat.SelectionChanged += (_, _) =>
        {
            if (stat.SelectedItem is Choice choice)
            {
                var scopes = templates
                    .Where(value => value.StatKey == statNames[choice.Id].StatKey)
                    .Select(value => value.Target)
                    .Distinct()
                    .ToArray();
                target.ItemsSource = scopes;
                target.SelectedIndex = scopes.Length == 1 ? 0 : -1;
            }
            UpdateSummary();
        };
        target.SelectionChanged += (_, _) =>
        {
            if (Candidate() is { } candidate)
            {
                basis.SelectedIndex = candidate.CanScale ? 1 : 0;
            }
            UpdateSummary();
        };
        basis.SelectionChanged += (_, _) => UpdateSummary();
        amount.TextChanged += (_, _) => UpdateSummary();
        decrease.IsCheckedChanged += (_, _) => UpdateSummary();
        Filter();
        foreach (var control in new Control[] { search, stat, target, amount, decrease, basis, summary, error })
        {
            builder.Children.Add(control);
        }
        builder.Children.Add(
            Button(
                "Add bonus",
                () =>
                {
                    try
                    {
                        var candidate = Candidate() ?? throw new InvalidOperationException("Choose a stat and target.");
                        SkillBonusBuilder.Add(
                            form,
                            options,
                            candidate,
                            double.Parse(amount.Text!, CultureInfo.InvariantCulture),
                            decrease.IsChecked == true,
                            basis.SelectedIndex == 1
                        );
                        changed();
                        error.Text = "";
                        Refresh();
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or FormatException or OverflowException)
                    {
                        error.Text = exception.Message;
                    }
                }
            )
        );
        container.Children.Add(new Border { Classes = { "panel" }, Child = builder });
        container.Children.Add(Technical(form, options, editable, changed));
        return container;
    }

    private static Control Technical(SkillForm form, SkillEditorChoices options, bool editable, Action changed)
    {
        StackPanel panel = new() { Spacing = 10, IsEnabled = editable };
        StackPanel rows = new() { Spacing = 10 };
        void Refresh()
        {
            rows.Children.Clear();
            foreach (var value in form.Attributes.ToArray())
            {
                StackPanel row = new() { Spacing = 6 };
                row.Children.Add(
                    Pick(
                        "Bonus attribute",
                        options.Attributes,
                        value.AttributeId,
                        id =>
                        {
                            value.AttributeId = id;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Number(
                        "Stored value",
                        value.Value,
                        number =>
                        {
                            value.Value = number;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Button(
                        "Remove attribute",
                        () =>
                        {
                            form.Attributes.Remove(value);
                            changed();
                            Refresh();
                        }
                    )
                );
                rows.Children.Add(row);
            }
            foreach (var value in form.Effects.ToArray())
            {
                StackPanel row = new() { Spacing = 6 };
                row.Children.Add(
                    Pick(
                        "Effect rule",
                        options.Effects,
                        value.EffectId,
                        id =>
                        {
                            value.EffectId = id;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Check(
                        "Default effect",
                        value.IsDefault,
                        enabled =>
                        {
                            value.IsDefault = enabled;
                            changed();
                        }
                    )
                );
                row.Children.Add(
                    Button(
                        "Remove effect",
                        () =>
                        {
                            form.Effects.Remove(value);
                            changed();
                            Refresh();
                        }
                    )
                );
                rows.Children.Add(row);
            }
        }
        Refresh();
        panel.Children.Add(
            new TextBlock
            {
                Classes = { "muted" },
                Text = "Unrecognized and combined rules remain here. Stored values alone do not create bonuses.",
                TextWrapping = TextWrapping.Wrap,
            }
        );
        panel.Children.Add(rows);
        panel.Children.Add(
            Button(
                "Add attribute",
                () =>
                {
                    form.Attributes.Add(new() { AttributeId = options.Attributes.First(value => value.Available).Id });
                    changed();
                    Refresh();
                }
            )
        );
        panel.Children.Add(
            Button(
                "Add effect rule",
                () =>
                {
                    form.Effects.Add(new() { EffectId = options.Effects.First(value => value.Available).Id });
                    changed();
                    Refresh();
                }
            )
        );
        if (SkillBonusEditing.CanConfigureMining(form, options) && SkillBonusEditing.HasMiningRules(form, options))
        {
            panel.Children.Add(
                Button(
                    "Repair mining rules to scale per level",
                    () =>
                    {
                        SkillBonusEditing.AddMining(form, options);
                        changed();
                        Refresh();
                    }
                )
            );
        }
        return new Expander { Header = "Technical rules", Content = panel };
    }

    private static Control Pick(string label, IReadOnlyList<SkillEditorOption> options, int selected, Action<int> change)
    {
        StackPanel panel = new() { Spacing = 4 };
        panel.Children.Add(
            new TextBlock
            {
                Text = label,
                Classes = { "label" },
                TextWrapping = TextWrapping.Wrap,
            }
        );
        TextBox search = new() { PlaceholderText = "Search " + label.ToLowerInvariant() };
        ComboBox picker = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
        void Filter()
        {
            var current = options.FirstOrDefault(value => value.Id == selected) ?? new(selected, "Unknown " + selected);
            picker.ItemsSource = new[] { current }
                .Concat(SkillChoiceSearch.Find(options, search.Text ?? "", selected))
                .Select(value => new Choice(value.Id, value.Name + " (" + value.Id + ")"))
                .ToArray();
            picker.SelectedIndex = 0;
        }
        Filter();
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is Choice value && value.Id != selected)
            {
                selected = value.Id;
                change(selected);
            }
        };
        search.TextChanged += (_, _) => Filter();
        panel.Children.Add(search);
        panel.Children.Add(picker);
        return panel;
    }

    private static Control Text(string label, string value, Action<string> change, bool multiline = false)
    {
        StackPanel panel = new() { Spacing = 4 };
        panel.Children.Add(
            new TextBlock
            {
                Text = label,
                Classes = { "label" },
                TextWrapping = TextWrapping.Wrap,
            }
        );
        TextBox input = new()
        {
            Text = value,
            AcceptsReturn = multiline,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = multiline ? 100 : 0,
        };
        input.TextChanged += (_, _) => change(input.Text ?? "");
        panel.Children.Add(input);
        return panel;
    }

    private static Control Number(string label, double value, Action<double> change) =>
        Text(
            label,
            value.ToString(CultureInfo.InvariantCulture),
            text => change(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : double.NaN)
        );

    private static Control Check(string label, bool value, Action<bool> change)
    {
        CheckBox input = new() { Content = label, IsChecked = value };
        input.IsCheckedChanged += (_, _) => change(input.IsChecked == true);
        return input;
    }

    private static Button Button(string label, Action click)
    {
        Button button = new() { Content = label, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => click();
        return button;
    }
}
