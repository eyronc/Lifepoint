using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Lifepoint.Web.Components.Forms;

/// <summary>
/// Plugs the shared FluentValidation validators (Lifepoint.Shared) into an EditForm, so the browser
/// and the API enforce identical rules. Place inside an EditForm: &lt;FluentValidationValidator /&gt;.
/// </summary>
public sealed class FluentValidationValidator : ComponentBase, IDisposable
{
    [CascadingParameter] private EditContext? EditContext { get; set; }
    [Inject] private IServiceProvider Services { get; set; } = null!;

    private IValidator _validator = null!;
    private ValidationMessageStore _messages = null!;
    private EditContext _context = null!;

    protected override void OnInitialized()
    {
        _context = EditContext ?? throw new InvalidOperationException(
            $"{nameof(FluentValidationValidator)} must be placed inside an EditForm.");

        var validatorType = typeof(IValidator<>).MakeGenericType(_context.Model.GetType());
        _validator = (IValidator)(Services.GetService(validatorType) ?? throw new InvalidOperationException(
            $"No FluentValidation validator is registered for {_context.Model.GetType().Name}."));

        _messages = new ValidationMessageStore(_context);
        _context.OnValidationRequested += ValidateModel;
        _context.OnFieldChanged += ValidateField;
    }

    private void ValidateModel(object? sender, ValidationRequestedEventArgs e)
    {
        _messages.Clear();
        foreach (var error in _validator.Validate(new ValidationContext<object>(_context.Model)).Errors)
            _messages.Add(_context.Field(error.PropertyName), error.ErrorMessage);
        _context.NotifyValidationStateChanged();
    }

    private void ValidateField(object? sender, FieldChangedEventArgs e)
    {
        var field = e.FieldIdentifier;
        _messages.Clear(field);
        foreach (var error in _validator.Validate(new ValidationContext<object>(_context.Model)).Errors
                     .Where(x => x.PropertyName == field.FieldName))
            _messages.Add(field, error.ErrorMessage);
        _context.NotifyValidationStateChanged();
    }

    public void Dispose()
    {
        if (_context is null) return;
        _context.OnValidationRequested -= ValidateModel;
        _context.OnFieldChanged -= ValidateField;
    }
}
