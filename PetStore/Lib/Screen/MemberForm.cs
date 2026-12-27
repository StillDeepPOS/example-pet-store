using Google.Protobuf.Collections;
using StillDeep.Intelligence.Contracts.V1;

namespace StillDeep.Examples.PetStore.Screen;

/// <summary>
/// What the post's customer form lets you type: name, contact details, main address (line 1, city, postal code) and note.
/// A field left empty is empty; the rest of the record (birth date, language, newsletter, line 2, province) is not typed.
/// </summary>
public sealed record MemberForm(
    string FirstName,
    string LastName,
    string Phone,
    string Email,
    string Line1,
    string City,
    string PostalCode,
    string Notes);

/// <summary>
/// Contract requests for a record typed at the post (<c>MemberService.CreateMember</c>, <c>UpdateMember</c>). The author is
/// the shift's employee, never named here. The update is partial: an empty field keeps its value, and a field erased on
/// screen (first name, last name, phone, email, note) goes into <c>clear_fields</c>; what the screen does not show stays as is.
/// </summary>
public static class MemberRequests
{
    /// <summary>Province of a first address, like the register.</summary>
    private const string DefaultRegion = "QC";

    /// <summary>Country of an address that does not give one.</summary>
    private const string DefaultCountry = "CA";

    /// <summary>The record's main address, otherwise the first one; null without an address.</summary>
    public static MemberAddress? PrimaryAddress(Member? member)
        => member is null ? null : member.Addresses.FirstOrDefault(a => a.IsPrimary) ?? member.Addresses.FirstOrDefault();

    /// <summary>
    /// Creation under <paramref name="memberId"/>, the id chosen by the screen for this gesture: a request resent under the
    /// same id finds the record already made instead of creating a second one.
    /// </summary>
    public static CreateMemberRequest Create(MemberForm form, string memberId)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentException.ThrowIfNullOrWhiteSpace(memberId);
        CreateMemberRequest request = new()
        {
            MemberId = memberId,
            FirstName = form.FirstName.Trim(),
            LastName = form.LastName.Trim(),
            Email = form.Email.Trim(),
            Phone = form.Phone.Trim(),
            Notes = form.Notes.Trim(),
        };
        if (AddressOf(form, null) is { } address)
        {
            request.Address = address;
        }
        return request;
    }

    /// <summary>
    /// Update of <paramref name="existing"/> with what was typed; an erased field, first and last name included, is emptied
    /// through <c>clear_fields</c>. Both names erased: the post refuses (<c>name_required</c>); it rebuilds the display name.
    /// </summary>
    public static UpdateMemberRequest Update(Member existing, MemberForm form)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(form);
        UpdateMemberRequest request = new() { MemberId = existing.MemberId };
        request.FirstName = Kept(form.FirstName, existing.FirstName, "first_name", request.ClearFields);
        request.LastName = Kept(form.LastName, existing.LastName, "last_name", request.ClearFields);
        request.Email = Kept(form.Email, existing.Email, "email", request.ClearFields);
        request.Phone = Kept(form.Phone, existing.Phone, "phone", request.ClearFields);
        request.Notes = Kept(form.Notes, existing.Notes, "notes", request.ClearFields);
        if (AddressOf(form, existing) is { } address)
        {
            request.Address = address;
        }
        return request;
    }

    /// <summary>The typed value; empty while the record had one, the field goes into <paramref name="cleared"/>.</summary>
    private static string Kept(string typed, string current, string field, RepeatedField<string> cleared)
    {
        string value = typed.Trim();
        if (value.Length == 0 && !string.IsNullOrWhiteSpace(current))
        {
            cleared.Add(field);
        }
        return value;
    }

    /// <summary>
    /// Typed main address: line 1 and city required, otherwise none (the record keeps its own). Line 2, province and country
    /// come from the current address of <paramref name="existing"/>; a first address takes the store's province and country.
    /// </summary>
    public static MemberAddress? AddressOf(MemberForm form, Member? existing)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (string.IsNullOrWhiteSpace(form.Line1) || string.IsNullOrWhiteSpace(form.City))
        {
            return null;
        }
        MemberAddress? current = PrimaryAddress(existing);
        return new MemberAddress
        {
            Line1 = form.Line1.Trim(),
            Line2 = current?.Line2 ?? string.Empty,
            City = form.City.Trim(),
            Region = current is null ? DefaultRegion : current.Region,
            PostalCode = form.PostalCode.Trim(),
            Country = current is { Country.Length: > 0 } ? current.Country : DefaultCountry,
        };
    }
}
