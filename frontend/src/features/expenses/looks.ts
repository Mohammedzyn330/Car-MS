export const statusLooks = {
  Draft: 'info', Submitted: 'waiting', PendingApproval: 'waiting', CorrectionRequired: 'info', Resubmitted: 'waiting',
  Approved: 'good', Rejected: 'bad',
} as const

export const actionLooks = {
  Approve: 'good', Reject: 'bad', RequestCorrection: 'info', RequestInformation: 'waiting',
  ProvideInformation: 'info', Resubmit: 'info', DecideFine: 'info',
} as const
