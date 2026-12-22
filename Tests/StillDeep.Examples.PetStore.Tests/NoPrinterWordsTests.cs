using StillDeep.Examples.PetStore.Shell;
using StillDeep.Examples.PetStore.Shell.Dialogs;
using StillDeep.Examples.PetStore.Shell.Views;
using StillDeep.Examples.PetStore.Shell.Chat;
using StillDeep.Examples.PetStore.Shell.Ui;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Tests;

/// <summary>
/// A post without a linked printer returns PRINTING_STATE_NO_PRINTER. The screen says so as is (nothing came out on
/// paper), in French and English, without presenting it as a failure or as a receipt sent.
/// </summary>
public sealed class NoPrinterWordsTests
{
    [Fact]
    public void A_register_without_a_printer_says_the_receipt_is_not_printed_without_an_error()
    {
        (string fr, bool frProblem) = SaleWords.Printed("Vente RE1.", PrintingState.NoPrinter, false, Lang.French);
        (string en, bool enProblem) = SaleWords.Printed("Sale RE1.", PrintingState.NoPrinter, false, Lang.English);

        Assert.Equal("Vente RE1. Aucune imprimante au poste : le reçu n'est pas imprimé.", fr);
        Assert.Equal("Sale RE1. No printer at this register: the receipt is not printed.", en);
        Assert.False(frProblem);
        Assert.False(enProblem);
        Assert.DoesNotContain("envoyé", fr, StringComparison.Ordinal);
    }

    [Fact]
    public void Sent_stays_sent_and_a_failure_stays_a_problem()
    {
        (string sent, bool sentProblem) = SaleWords.Printed(string.Empty, PrintingState.Sent, false, Lang.French);
        Assert.Equal("Reçu envoyé à l'imprimante.", sent.Trim());
        Assert.False(sentProblem);
        (string text, bool problem) = SaleWords.Printed(string.Empty, PrintingState.NotConfirmed, false, Lang.English);
        Assert.Equal("Printing not confirmed.", text.Trim());
        Assert.True(problem);
    }

}
