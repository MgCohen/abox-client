using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ABox.Morph;
using ABox.Morph.Demo;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddMorph(o => { o.LoadTimeout = 1500; o.SwapDelay = 0; });

// Step 5 (proposal §7.1): a per-material tempo override. Glass-raised reuses Raised's choreography
// (stagger/scatter) but enters slower with a calm ease-out instead of neu's springy overshoot — the
// frost settling in, not a bevel springing up. Library default is no override (a material reuses the
// style tempo); this is the demo opting in, keyed to glass only, so neu-raised is untouched.
builder.Services.AddMaterialTransition(
    MorphMaterial.Glass,
    RaisedStyle.Transition with { EnterMs = 660, EnterEase = "cubic-bezier(0.22, 0.61, 0.36, 1)" });

var host = builder.Build();
await host.Services.DetectReducedMotionAsync();
await host.RunAsync();
