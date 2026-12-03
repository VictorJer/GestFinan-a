import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { MANUAL_ONLY_SYNC_MODE_PARAMETER, manualOnlyAuthTarget } from './manual-only-sync-mode';
import { SessionService } from './session';

// Autoriza a sessão local e repassa ao login somente o opt-in manual validado em loopback.
export const authenticatedSessionGuard: CanActivateFn = (route) => {
  const session = inject(SessionService);
  const router = inject(Router);

  if (session.currentSession() !== null) {
    return true;
  }

  const hostname = inject(DOCUMENT).location?.hostname ?? '';
  const destination = manualOnlyAuthTarget(
    '/login',
    hostname,
    route.queryParamMap.getAll(MANUAL_ONLY_SYNC_MODE_PARAMETER),
  );
  return router.parseUrl(destination);
};
