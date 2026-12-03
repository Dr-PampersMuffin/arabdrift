// Q8 Drift: Game Center real-time matches (2-4 players), peer to peer. Invite friends or auto-match through Apple's
// matchmaker screen, accept invites from Messages / Game Center, send and receive small binary packets.
// Bridged to C# (Online/Net/NetTransport.cs, GameKitTransport) through plain C functions and callbacks.
#import <GameKit/GameKit.h>
#import <UIKit/UIKit.h>

typedef void (*DKMatchCb)(int state);                                                   // 1 found, 0 cancelled, <0 failed
typedef void (*DKDataCb)(const char* player, const unsigned char* data, int len);
typedef void (*DKPeerCb)(const char* player, const char* name, int connected);

static DKMatchCb sMatchCb;
static DKDataCb sDataCb;
static DKPeerCb sPeerCb;

extern UIViewController* UnityGetGLViewController();

@interface DKMatchDelegate : NSObject <GKMatchmakerViewControllerDelegate, GKMatchDelegate, GKLocalPlayerListener>
@property (nonatomic, strong) GKMatch* match;
@end

static DKMatchDelegate* sDel;

@implementation DKMatchDelegate

- (void)present:(GKMatchmakerViewController*)vc
{
    if (vc == nil) { if (sMatchCb) sMatchCb(-1); return; }
    vc.matchmakerDelegate = self;
    [UnityGetGLViewController() presentViewController:vc animated:YES completion:nil];
}

- (void)matchmakerViewControllerWasCancelled:(GKMatchmakerViewController*)vc
{
    [vc dismissViewControllerAnimated:YES completion:nil];
    if (sMatchCb) sMatchCb(0);
}

- (void)matchmakerViewController:(GKMatchmakerViewController*)vc didFailWithError:(NSError*)error
{
    [vc dismissViewControllerAnimated:YES completion:nil];
    if (sMatchCb) sMatchCb(-1);
}

- (void)matchmakerViewController:(GKMatchmakerViewController*)vc didFindMatch:(GKMatch*)m
{
    [vc dismissViewControllerAnimated:YES completion:nil];
    self.match = m;
    m.delegate = self;
    if (sMatchCb) sMatchCb(1);
    for (GKPlayer* p in m.players)
        if (sPeerCb) sPeerCb([p.gamePlayerID UTF8String], [p.displayName UTF8String], 1);
}

- (void)match:(GKMatch*)m didReceiveData:(NSData*)data fromRemotePlayer:(GKPlayer*)player
{
    if (sDataCb) sDataCb([player.gamePlayerID UTF8String], (const unsigned char*)data.bytes, (int)data.length);
}

- (void)match:(GKMatch*)m player:(GKPlayer*)player didChangeConnectionState:(GKPlayerConnectionState)state
{
    if (sPeerCb) sPeerCb([player.gamePlayerID UTF8String], [player.displayName UTF8String], state == GKPlayerStateConnected ? 1 : 0);
}

- (void)match:(GKMatch*)m didFailWithError:(NSError*)error
{
    if (sMatchCb) sMatchCb(-2);
}

// An invite accepted from Messages or the Game Center banner: open the matchmaker on that invite.
- (void)player:(GKPlayer*)player didAcceptInvite:(GKInvite*)invite
{
    GKMatchmakerViewController* vc = [[GKMatchmakerViewController alloc] initWithInvite:invite];
    [self present:vc];
}

@end

static char* DKCopy(NSString* s)
{
    const char* u = [(s ?: @"") UTF8String];
    char* r = (char*)malloc(strlen(u) + 1);
    strcpy(r, u);
    return r;
}

extern "C"
{
    void dk_gc_callbacks(DKMatchCb a, DKDataCb b, DKPeerCb c)
    {
        sMatchCb = a; sDataCb = b; sPeerCb = c;
        if (!sDel) sDel = [DKMatchDelegate new];
        [[GKLocalPlayer localPlayer] registerListener:sDel];
    }

    void dk_gc_find_match(int minPlayers, int maxPlayers)
    {
        if (!sDel) sDel = [DKMatchDelegate new];
        GKMatchRequest* r = [GKMatchRequest new];
        r.minPlayers = minPlayers;
        r.maxPlayers = maxPlayers;
        r.defaultNumberOfPlayers = maxPlayers;
        [sDel present:[[GKMatchmakerViewController alloc] initWithMatchRequest:r]];
    }

    int dk_gc_send(const unsigned char* data, int len, int reliable)
    {
        if (!sDel || !sDel.match) return 0;
        NSError* e = nil;
        BOOL ok = [sDel.match sendDataToAllPlayers:[NSData dataWithBytes:data length:len]
                                      withDataMode:(reliable ? GKMatchSendDataReliable : GKMatchSendDataUnreliable)
                                             error:&e];
        return ok ? 1 : 0;
    }

    const char* dk_gc_local_id() { return DKCopy([GKLocalPlayer localPlayer].gamePlayerID); }
    const char* dk_gc_local_name() { return DKCopy([GKLocalPlayer localPlayer].displayName); }

    void dk_gc_leave()
    {
        if (sDel && sDel.match) { [sDel.match disconnect]; sDel.match.delegate = nil; sDel.match = nil; }
    }
}
