using System.Text;
using FluentAssertions;
using Lifepoint.Application.Abstractions;
using Lifepoint.Domain.Entities;
using Lifepoint.Infrastructure.Documents;
using Lifepoint.Shared.Clinical;

namespace Lifepoint.UnitTests.Clinical;

public class ClinicalTests
{
    [Fact]
    public void Prescription_items_are_numbered_in_entry_order_and_replaced_as_a_set()
    {
        var rx = new Prescription(Guid.NewGuid(), DateTimeOffset.UtcNow);
        rx.ReplaceItems([("Amoxicillin", "500 mg", "3x a day", "7 days", null), ("Paracetamol", "500 mg", "as needed", "3 days", "Max 4 a day")]);

        rx.Items.Select(i => (i.Line, i.Drug)).Should().Equal((1, "Amoxicillin"), (2, "Paracetamol"));

        rx.ReplaceItems([("Cetirizine", "10 mg", "once a day", "5 days", null)]);
        rx.Items.Should().ContainSingle().Which.Line.Should().Be(1);
    }

    [Fact]
    public void A_bad_item_keeps_the_previous_list()
    {
        var rx = new Prescription(Guid.NewGuid(), DateTimeOffset.UtcNow);
        rx.ReplaceItems([("Amoxicillin", "500 mg", "3x a day", "7 days", null)]);

        rx.Invoking(r => r.ReplaceItems([("Ibuprofen", "200 mg", "2x", "3 days", null), ("", "1 mg", "x", "y", null)]))
            .Should().Throw<ArgumentException>();

        rx.Items.Should().ContainSingle().Which.Drug.Should().Be("Amoxicillin");
    }

    [Fact]
    public void Prescription_items_need_medicine_dosage_frequency_and_duration() =>
        new PrescriptionItemInputValidator().Validate(new PrescriptionItemInput()).Errors.Select(e => e.PropertyName)
            .Should().BeEquivalentTo("Drug", "Dosage", "Frequency", "Duration");

    [Fact]
    public void A_prescription_has_at_most_twenty_items()
    {
        var request = new SavePrescriptionRequest
        {
            Items = Enumerable.Range(0, ClinicalLimits.MaxPrescriptionItems + 1)
                .Select(i => new PrescriptionItemInput { Drug = $"Drug {i}", Dosage = "1", Frequency = "1", Duration = "1" }).ToList(),
        };

        new SavePrescriptionRequestValidator().Validate(request).IsValid.Should().BeFalse();
    }

    [Fact]
    public void An_empty_prescription_is_valid_because_it_removes_the_prescription() =>
        new SavePrescriptionRequestValidator().Validate(new SavePrescriptionRequest()).IsValid.Should().BeTrue();

    [Fact]
    public void Prescription_pdf_renders_a_valid_document()
    {
        var pdf = new PrescriptionDocument().Render(new PrescriptionDocumentData(
            "RX-ABC123", "March 1, 2027 10:30 AM", "March 1, 2027 10:00 AM", "Video consultation",
            "Dr. Maria Santos", "Cardiology", "PRC-0012345", "Ana Reyes", "May 4, 1988",
            [
                new PrescriptionDocumentItem("Amoxicillin", "500 mg", "3 times a day", "7 days", "After meals"),
                new PrescriptionDocumentItem("Paracetamol", "500 mg", "As needed", "3 days", null),
            ]));

        Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");
        pdf.Length.Should().BeGreaterThan(2_000);
        Encoding.Latin1.GetString(pdf).Should().Contain("Prescription RX-ABC123", "the title is in the document metadata");
    }
}
