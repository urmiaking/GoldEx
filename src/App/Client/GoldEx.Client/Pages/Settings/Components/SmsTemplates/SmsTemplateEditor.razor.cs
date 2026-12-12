using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Components.SmsTemplates;

public partial class SmsTemplateEditor
{
    [Parameter, EditorRequired] public SmsTemplateItemVm Model { get; set; }
    [Parameter, EditorRequired] public string[] Parameters { get; set; }
    [Parameter, EditorRequired] public SmsTemplateSubject Subject { get; set; }

    private void OnParameterClicked(string parameter)
    {
        Model.Body += $" ({parameter})";
    }

    private string GetStatusLabel() => Model.IsActive ? "فعال" : "غیرفعال";
}
