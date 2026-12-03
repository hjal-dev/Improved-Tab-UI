using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;

namespace ImprovedTabUI.Server;

[Injectable]
public class TraderOwnersRouter(JsonUtil jsonUtil, TraderOwners traderOwners) : StaticRouter(jsonUtil, new List<RouteAction>
{
    new RouteAction<EmptyRequestData>("/improvedtabui/traderowners",
        async (string url, EmptyRequestData info, MongoId sessionID, string output, CancellationToken cancellationToken) =>
            await new ValueTask<string>(jsonUtil.Serialize(traderOwners.Owners())))
})
{
}
