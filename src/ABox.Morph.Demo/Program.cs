using System.Net.Http;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
using ABox.Morph;
using ABox.Morph.Demo;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
// HeadOutlet lets hosted spikes inject their own <head> content (e.g. a scoped stylesheet) only
// while their pages are mounted — see spike/hosted/doc-render/Layout/MainLayout.razor.
builder.RootComponents.Add<HeadOutlet>("head::after");

// Host services shared by any hosted spike (see Spikes/SpikeManifest.cs), registered once:
//   • LazyAssemblyLoader pulls a spike's assemblies on navigation into /spikes/{slug} (App.razor).
//   • HttpClient lets a spike fetch its own static assets (_content/<spike>/...).
builder.Services.AddScoped<LazyAssemblyLoader>();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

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
