using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;

namespace ObjectsPreview.Server;

[Injectable(InjectionType.Singleton, OnLoadOrder.Routers)]
public sealed class ObjectsPreviewStaticRouter : StaticRouter
{
    internal const string MetadataRoute = "/objects-preview/metadata";

    public ObjectsPreviewStaticRouter(
        JsonUtil jsonUtil,
        ObjectsPreviewMetadataService metadataService)
        : base(jsonUtil, new RouteAction[]
        {
            new RouteAction<EmptyRequestData>(
                MetadataRoute,
                (url, request, sessionId, output, cancellationToken) =>
                    new ValueTask<string>(metadataService.BuildJson()))
        })
    {
    }
}
