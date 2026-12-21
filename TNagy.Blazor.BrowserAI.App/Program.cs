using TNagy.Blazor.BrowserAI;
using TNagy.Blazor.BrowserAI.App.Components;
using TNagy.Blazor.BrowserAI.App.Tools;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Registers the library. Every option is optional; these show the most useful ones.
builder.Services.AddBrowserModels(options =>
{
    // The share of the browser's device memory one model may use.
    options.MemoryBudgetFraction = 0.5;

    // Tools the chat offers by default: CurrentTimeTool is already listed, this adds one more.
    options.Tools.Add(new DiceRollTool());

    // Runtimes can be switched off by id. A runtime that is off is listed as unavailable.
    // options.RuntimeEnabled["webnn"] = false;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
