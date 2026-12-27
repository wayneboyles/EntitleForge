---
title: License page
description: A complete Blazor page for entering, checking and removing a license.
---

A page where an administrator of your app enters, checks or removes the license. It needs an interactive render mode.

```razor
@page "/license"
@attribute [Authorize(Roles = "Administrator")]
@implements IDisposable
@using EntitleForge.Validation
@using Microsoft.AspNetCore.Authorization
@inject LicenseService License
@inject ILogger<LicensePage> Logger

<PageTitle>License</PageTitle>
<h1>License</h1>

<div class="alert @(License.IsLicensed ? "alert-success" : "alert-warning")" role="status">
    @License.Current.Message
</div>

<dl>
    <dt>Machine ID</dt>
    <dd><code>@License.Machine.Id</code></dd>

    @if (License.Current.License is { } details)
    {
        <dt>Licensed to</dt>
        <dd>@details.CustomerName</dd>
        <dt>Edition</dt>
        <dd>@License.Product.EditionName(details.Edition)</dd>
        <dt>Features</dt>
        <dd>@License.Product.Describe(details.Features)</dd>
        <dt>Expires</dt>
        <dd>@(details.ExpiresUtc?.ToString("yyyy-MM-dd") ?? "Never")</dd>
    }

    @if (License.LastConfirmedUtc is { } confirmed)
    {
        <dt>Last confirmed online</dt>
        <dd>@confirmed.ToString("yyyy-MM-dd HH:mm") UTC</dd>
    }
</dl>

<label for="license-key">License key</label>
<textarea id="license-key" class="form-control" rows="5" @bind="_key" @bind:event="oninput"></textarea>

<button class="btn btn-primary" disabled="@(_busy || string.IsNullOrWhiteSpace(_key))" @onclick="ActivateAsync">Activate</button>
@if (License.ActivatedUtc is not null)
{
    <button class="btn" disabled="@_busy" @onclick="Remove">Remove license</button>
}
@if (License.ActivatedUtc is not null && License.ChecksOnline)
{
    <button class="btn" disabled="@_busy" @onclick="CheckNowAsync">Check now</button>
}

@if (_message is not null)
{
    <p role="alert">@_message</p>
}

@code {
    private string _key = "";
    private string? _message;
    private bool _busy;

    /// <summary>
    /// Stops listening for license changes.
    /// </summary>
    public void Dispose() => License.Changed -= OnLicenseChanged;

    /// <summary>
    /// Starts listening for license changes.
    /// </summary>
    protected override void OnInitialized() => License.Changed += OnLicenseChanged;

    private void OnLicenseChanged() => _ = InvokeAsync(StateHasChanged);

    private Task ActivateAsync() => RunAsync(async () =>
    {
        // A rejected key never replaces the license that is already active.
        var result = await License.ActivateAsync(_key);
        _message = result.Message;
        if (result.IsValid)
        {
            _key = "";
        }
    });

    private Task Remove() => RunAsync(() =>
    {
        License.Deactivate();
        _message = "The license was removed.";
        return Task.CompletedTask;
    });

    private Task CheckNowAsync() => RunAsync(async () =>
    {
        var outcome = await License.CheckOnlineAsync();
        _message = outcome == LicenseCheckOutcome.Failed ? License.LastCheckError : License.Current.Message;
    });

    private async Task RunAsync(Func<Task> action)
    {
        _busy = true;
        _message = null;
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The license file could not be written, for example because of folder permissions.
            Logger.LogError(ex, "Could not save the license to {Path}", License.StorageLocation);
            _message = "The license could not be saved. Check the permissions of the license folder.";
        }
        finally
        {
            _busy = false;
        }
    }
}
```

## Things to change

- **The role.** `Administrator` stands for whatever your app uses. Don't leave the page open: anyone who reaches it can replace or remove the license.
- **The styling.** The class names are Bootstrap's, which Tabler also uses.

`[Authorize]` only works when your app has authentication and authorization set up.

## How it behaves

- A rejected key never replaces the license that is already active, so a typing mistake can't lock the app.
- With online checks, `ActivateAsync` asks the server first and waits up to 30 seconds. The buttons are disabled meanwhile.
- **Check now** only appears for a license that is checked online.
- If the license file can't be written, the user sees a message and the path goes to the log.
