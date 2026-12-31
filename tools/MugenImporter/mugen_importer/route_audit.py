"""Separate current static lowering from independently certified source routes.

This report never promotes isolated proof profiles to whole-role or normal
roster approval, nor converts their route-local states into per-state coverage.
"""
from copy import deepcopy
from pathlib import Path
from tempfile import TemporaryDirectory

from .admitted_route import ROOT,PROFILE,archive_digest,matching_profiles,compile_route
from .mixed_route import PROFILE as MIXED_PROFILE
from .bound_capture import partial_profiles

# Evidence describes the exact proved scope, not arbitrary uses of state IDs.
PROOF={
    PROFILE:dict(attackerStates=[1550,1551,1552],
        host='BattleSimulation/BattleSession',
        proofStage='Q284',nativeMirrorCases=20,pairedFrames=3020,
        receiverScope='quiet mode0 standing, grounded hit, launch, borrowed body and owned wake',
        conditions=['human mode2 attacker','trusted initial root and geometry','normal attack variables',
                    'no active defender','neutral recovery inputs','fixed stage'],
        wholeRoleCertified=False),
    MIXED_PROFILE:dict(attackerStates=[230],host='BattleSimulation/BattleSession',
        proofStage='Q274',nativeMirrorCases=40,pairedFrames=15040,
        receiverScope='Krizalid-owned living 5120 after Zero-owned 231/232; once-only payment',
        conditions=['original ordered source pair','fixed stage','bounded ground contact, guard or miss','living return'],
        wholeRoleCertified=False),
}

def integrate(report,archive,mode,engine,output,*,receiver_archive=None):
    """Attach a scoped audit to the ordinary import report.

    Returns whether the explicit package request succeeded. Static import
    output is retained on a refused package request, never silently upgraded.
    """
    if mode not in ('diagnose','compile'):
        raise ValueError('unsupported source route audit mode')
    output=Path(output).resolve()
    if output.is_relative_to(ROOT):
        raise ValueError('private source route report output required')
    coverage=report.get('coverage')
    if not isinstance(coverage,dict):
        raise ValueError('source route audit requires whole-character coverage')
    parsed=set(coverage['parsed']);generated=set(coverage['generated']);closed=set(coverage['dependencyClosed'])
    if not closed<=generated<=parsed:
        raise ValueError('inconsistent static coverage')
    static=dict(parsed=len(parsed),generated=len(generated),dependencyClosed=len(closed),
        parsedNotDependencyClosed=len(parsed-closed),generatedNotDependencyClosed=len(generated-closed),
        coreVerified=len(coverage['coreVerified']),windowsVerified=len(coverage['windowsVerified']),
        explicitGapOccurrences=len(report['gaps']),status=report['status'],
        basis='supplied source-domain and policy only')
    source=dict(kind='archive' if archive is not None else 'source-files',archiveSha256=None)
    runtime=dict(matchedProfileCount=0,profiles=[],wholeRoleCertified=False,formalRosterReady=False,
        packageStatus='no-certified-route')
    audit=dict(schemaVersion=1,sourceIdentity=source,staticCoverage=static,runtime=runtime,
        separation='route proof is isolated from ordinary fighter/binding and per-state runtime coverage')
    report['sourceRouteAudit']=audit
    if archive is None:
        if mode=='compile':raise ValueError('route package requires an authorized archive')
        return True
    try:
        digest=archive_digest(archive,max_bytes=512*1024*1024)
        if digest!=report.get('zipSha256'):
            raise ValueError('archive changed after the static source compile')
    except (ValueError,OSError) as error:
        runtime.update(packageStatus='failed',failureReason=str(error))
        return False
    source['archiveSha256']=digest
    receiver_digest=None
    if receiver_archive is not None:
        try:
            receiver_digest=archive_digest(receiver_archive,max_bytes=512*1024*1024)
        except (ValueError,OSError) as error:
            runtime.update(packageStatus='failed',failureReason=str(error))
            return False
        source['receiverArchiveSha256']=receiver_digest
        static['basis']='issuer source-domain and policy only; receiver identity used for runtime route selection'
    partial=partial_profiles(digest,receiver_digest)
    if partial:runtime['partialCaptureProfiles']=partial
    matches=matching_profiles(digest,receiver_digest)
    for profile in matches:
        if profile not in PROOF:raise ValueError('route profile lacks runtime scope metadata')
        proof=deepcopy(PROOF[profile])
        runtime['profiles'].append(dict(profile=profile,**proof,
            package=dict(status='not-requested',relativeDirectory=None,manifestSha256=None)))
    runtime['matchedProfileCount']=len(matches)
    if not matches:
        return mode=='diagnose'
    runtime['packageStatus']='not-requested'
    if mode=='diagnose':
        return True
    if engine is None:
        raise ValueError('explicit pinned runtime engine required')
    # Publish the whole isolated route directory only after every matched
    # profile succeeds. Leave ordinary static outputs available on failure.
    destination=output/'admitted-routes'
    try:
        if destination.exists():raise ValueError('route output already exists')
        with TemporaryDirectory(prefix='.admitted-',dir=output) as temp:
            stage=Path(temp)/'admitted-routes';stage.mkdir(mode=0o700)
            digests={profile:compile_route(archive,engine,stage/profile,profile,receiver_archive=receiver_archive) for profile in matches}
            if destination.exists():raise ValueError('route output already exists')
            stage.rename(destination)
    except (ValueError,KeyError,OSError) as error:
        runtime.update(packageStatus='failed',failureReason=str(error))
        for row in runtime['profiles']:row['package']['status']='not-emitted'
        return False
    for row in runtime['profiles']:
        name=row['profile']
        row['package']=dict(status='compiled',relativeDirectory='admitted-routes/'+name,
            manifestSha256=digests[name])
    runtime['packageStatus']='compiled'
    return True
