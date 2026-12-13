export default {
  paths: ['../features/**/*.feature'],
  import: ['e2e/support/**/*.ts', 'e2e/steps/**/*.ts'],
  tags: '@web and not @manual and not @ignore',
  format: ['progress', 'html:e2e/reports/report.html'],
};
