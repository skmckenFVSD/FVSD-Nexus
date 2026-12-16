export const helpTopics = {
  navigation: 'find-your-way-around',
  classes: 'find-your-class',
  classFilters: 'class-assignment-filters',
  classReporting: 'class-assignment-reporting',
  sectionGroups: 'what-each-section-group-shows',
  student: 'open-a-student',
  screeners: 'read-a-students-assessment-history',
  screenerDashboard: 'student-screeners-dashboard',
  screenerFilters: 'student-screeners-filters',
  connectivity: 'student-connectivity',
  connectivityFilters: 'student-connectivity-filters',
  connectivitySurvey: 'view-a-connectivity-survey',
  connectivityHistory: 'student-connectivity-history',
  addTosrec: 'add-a-tosrec-assessment',
  editAssessment: 'edit-an-assessment',
  tosrec: 'tosrec-assessment-guidance',
  toswrf: 'toswrf-assessment-guidance',
  towre: 'towre-assessment-guidance',
  ctopp: 'ctopp-assessment-guidance',
  lens: 'lens-assessment-guidance',
  adlof: 'adlof-assessment-guidance',
  nlm: 'nlm-assessment-guidance',
  celfp: 'celf-p-assessment-guidance',
  wrat5: 'wrat-5-assessment-guidance',
  pnsa: 'pnsa-assessment-guidance',
  programPlans: 'open-a-students-plan-history',
  modules: 'choose-the-plan-modules',
  compose: 'compose-a-plan',
  documents: 'manage-documents',
  signatures: 'manage-signatures',
  externalTeam: 'external-team-members',
  settings: 'check-your-settings',
  analytics: 'open-the-overview',
} as const

export function assessmentHelpTopic(assessmentType: string): string {
  switch (assessmentType.trim().toUpperCase()) {
    case 'TOSREC': return helpTopics.tosrec
    case 'TOSWRF': return helpTopics.toswrf
    case 'TOWRE': case 'TOWRE RW': case 'TOWRE NW': return helpTopics.towre
    case 'CTOPP': return helpTopics.ctopp
    case 'LENS': return helpTopics.lens
    case 'ADLOF': return helpTopics.adlof
    case 'NLM': return helpTopics.nlm
    case 'CELF-P': return helpTopics.celfp
    case 'WRAT-5': return helpTopics.wrat5
    case 'PNSA': return helpTopics.pnsa
    default: return helpTopics.screeners
  }
}

export function guideTopicUrl(topic: string, embedded = false, compact = false) {
  return `/help/index.html${embedded ? `?embed=1${compact ? '&compact=1' : ''}` : ''}#${encodeURIComponent(topic)}`
}

export type GuideTopic = { id: string; title: string; chapter: string; source: string }
export function matchingGuideTopics(topics: GuideTopic[], search: string) {
  const words = search.trim().toLocaleLowerCase().split(/\s+/).filter(Boolean)
  return topics.filter(topic => words.every(word => `${topic.title} ${topic.chapter}`.toLocaleLowerCase().includes(word)))
}
