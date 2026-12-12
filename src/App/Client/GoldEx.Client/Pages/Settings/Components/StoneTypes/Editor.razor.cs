using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.StoneTypes;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using System;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings.Components.StoneTypes;

public partial class Editor
{
    [Parameter] public Guid? Id { get; set; }
    [Parameter] public StoneTypeVm Model { get; set; } = new();

    private Task Submit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy)
            return;

        if (Id is null)
        {
            var request = StoneTypeVm.ToCreateRequest(Model);
            await SendRequestAsync<IStoneTypeService>(
                action: (s, ct) => s.CreateAsync(request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
        else
        {
            var request = StoneTypeVm.ToUpdateRequest(Model);
            await SendRequestAsync<IStoneTypeService>(
                action: (s, ct) => s.UpdateAsync(Model.Id, request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
    }

    private void Close() => Session.Cancel();
}
