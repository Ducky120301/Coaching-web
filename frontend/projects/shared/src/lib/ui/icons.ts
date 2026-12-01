// SVG path lấy nguyên văn từ prototype (stroke currentColor, width 2)
export const ICONS = {
  home: '<rect x="3" y="3" width="7" height="9" rx="2"></rect><rect x="14" y="3" width="7" height="5" rx="2"></rect><rect x="14" y="12" width="7" height="9" rx="2"></rect><rect x="3" y="16" width="7" height="5" rx="2"></rect>',
  today: '<circle cx="12" cy="12" r="4"></circle><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"></path>',
  plus: '<path d="M12 5v14M5 12h14"></path>',
  search: '<circle cx="11" cy="11" r="7"></circle><path d="M20 20l-3.5-3.5"></path>',
  userPlus: '<circle cx="10" cy="8" r="4"></circle><path d="M3 21c0-4 3-6 7-6 1.5 0 2.8.3 3.9.8M19 14v6M16 17h6"></path>',
  dumbbell: '<path d="M6 8v8M18 8v8M3 10v4M21 10v4M6 12h12"></path>',
  bowl: '<path d="M12 21c-4.4 0-8-3.6-8-8h16c0 4.4-3.6 8-8 8z"></path><path d="M8 9c0-2 1-4 4-6M14 6c1-1 3-1 4 0"></path>',
} as const;
