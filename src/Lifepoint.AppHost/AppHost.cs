// Local orchestration without containers: runs the API and the Blazor web app against your locally
// installed PostgreSQL. The API reads ConnectionStrings:lifepointdb from its own user-secrets (see README).
var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddProject<Projects.Lifepoint_Api>("api")
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.Lifepoint_Web>("web")
    .WithReference(api)
    .WaitFor(api)
    .WithExternalHttpEndpoints();

builder.Build().Run();
