using System.Text.RegularExpressions;
using StillDeep.Examples.PetStore.Screen;
using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// Bilingual posts: a screen's language (<see cref="Lang"/>) is checked for real: amounts,
/// dates, number input, contract refusals, post notices and payment methods.
/// </summary>
public sealed class DesktopLanguageTests
{
    [Fact]
    public void A_screen_picks_its_words_in_its_language()
    {
        Assert.Equal("Close", Lang.English.L("Fermer", "Close"));
        Assert.Equal("Fermer", Lang.French.L("Fermer", "Close"));
    }

    /// <summary>A screen shown in English formats its amounts, quantities and dates the English way.</summary>
    [Fact]
    public void An_english_screen_formats_amounts_and_dates_in_english()
    {
        Assert.Equal("$1,234.50", Lang.English.Cents(123_450));
        Assert.Equal("1 234,50 $", Normalize(Lang.French.Cents(123_450)));
        Assert.Equal("12.50", Lang.English.AmountInput(1_250));
        Assert.Equal("12,50", Lang.French.AmountInput(1_250));
        Assert.Equal("2.5 kg", Lang.English.Quantity(2.5m, "kg"));
        Assert.Equal("Tuesday, November 3, 2026", Lang.English.DateLabel(new DateTime(2026, 11, 3)));
        Assert.Equal("mardi 3 novembre 2026", Lang.French.DateLabel(new DateTime(2026, 11, 3)));
        Assert.Equal("1h 05m", Lang.English.Duration(65));
        Assert.Equal("1 h 05", Lang.French.Duration(65));
        Assert.Equal("45 min", Lang.English.Duration(45));
        Assert.Equal("7 jours", Lang.French.Duration(7 * 24 * 60));
        Assert.Equal("1 day", Lang.English.Duration(24 * 60));
        Assert.Equal("25 h 00", Lang.French.Duration(25 * 60));
    }

    /// <summary>
    /// In English the comma only groups thousands: « 1,000 » is a thousand dollars, never 1,00 $, and « 12,50 » is
    /// refused. In French the comma stays the decimal separator.
    /// </summary>
    [Theory]
    [InlineData("1,000", true, 1000)]
    [InlineData("1,250.00", true, 1250)]
    [InlineData("12.50", true, 12.5)]
    [InlineData("$ 7", true, 7)]
    [InlineData("12,50", false, 0)]
    [InlineData("1,2345", false, 0)]
    public void English_amounts_read_the_comma_as_a_thousands_separator(string text, bool valid, double expected)
    {
        Assert.Equal(valid, Lang.English.TryParseAmount(text, out decimal value));
        if (valid) Assert.Equal((decimal)expected, value);
    }

    [Theory]
    [InlineData("12,50", 12.5)]
    [InlineData("12.50", 12.5)]
    [InlineData("1 000", 1000)]
    public void French_amounts_keep_the_decimal_comma(string text, double expected)
    {
        Assert.True(Lang.French.TryParseAmount(text, out decimal value));
        Assert.Equal((decimal)expected, value);
    }

    [Fact]
    public void A_mistyped_number_is_explained_in_the_language_of_the_screen()
    {
        Assert.False(Lang.English.TryRead("12,50", "Amount", out _, out string? english));
        Assert.Equal("Amount: \"12,50\" is not a valid number.", english);
        Assert.False(Lang.French.TryRead("abc", "Montant", out _, out string? french));
        Assert.Equal("Montant : « abc » n'est pas un nombre valide.", french);
    }

    /// <summary>A contract refusal is told with the post's texts in the window's language (its contract opened in that language).</summary>
    [Fact]
    public async Task Common_refusals_are_explained_in_englishAsync()
    {
        await using PostScreen english = await PostScreen.OpenAsync(PostScreenTests.Post(),
            new PostScreenOptions { PostLabel = "Store register", Culture = Lang.English.Culture, DisplayLocale = Lang.English.Culture.Name });
        Assert.Equal("This shift is closed.", english.Explain(PostScreenTests.Refused("shift_closed")));
        await using PostScreen french = await PostScreen.OpenAsync(PostScreenTests.Post(),
            new PostScreenOptions { PostLabel = "Caisse boutique", Culture = Lang.French.Culture, DisplayLocale = Lang.French.Culture.Name });
        Assert.Equal("Ce quart est fermé.", french.Explain(PostScreenTests.Refused("shift_closed")));
    }

    /// <summary>A payment method carries the name the session returns, already in the post's language; its code when it has none.</summary>
    [Fact]
    public void A_payment_method_keeps_the_name_given_by_the_session()
    {
        Assert.Equal("Cash", Lang.PaymentMethod("cash", "Cash"));
        Assert.Equal("Comptant", Lang.PaymentMethod("cash", "Comptant"));
        Assert.Equal("Petty cash", Lang.PaymentMethod("cash", "Petty cash"));
        Assert.Equal("cash", Lang.PaymentMethod("cash", null));
        Assert.Equal("gift_card", Lang.PaymentMethod("gift_card", " "));
    }

    /// <summary>In English a quantity or weight has no thousands separator; an amount does.</summary>
    [Fact]
    public void English_quantities_refuse_the_thousands_separator()
    {
        Assert.False(Lang.English.TryParseQuantity("1,250", out _));
        Assert.True(Lang.English.TryParseQuantity("1.5", out decimal half));
        Assert.Equal(1.5m, half);
        Assert.True(Lang.French.TryParseQuantity("1,5", out decimal french));
        Assert.Equal(1.5m, french);
        Assert.False(Lang.English.TryRead("1,250", "Quantity", out _, out string? error, quantity: true));
        Assert.Contains("thousands separator", error, StringComparison.Ordinal);
        Assert.True(Lang.English.TryRead("1,250", "Amount", out decimal amount, out _));
        Assert.Equal(1250m, amount);
    }

    /// <summary>Non-breaking spaces of the French culture replaced, for comparison.</summary>
    private static string Normalize(string text) => text.Replace('\u00A0', ' ').Replace('\u202F', ' ');

    [Theory]
    [InlineData("100000000000000000000")]
    [InlineData("1000000000.01")]
    [InlineData("-99999999999")]
    public void A_huge_typed_number_is_refused_in_both_languages(string text)
    {
        Assert.False(Lang.English.TryParseAmount(text, out _));
        Assert.False(Lang.French.TryParseAmount(text, out _));
        Assert.False(Lang.English.TryParseQuantity(text, out _));
    }
}
