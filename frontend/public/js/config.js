// API url - if you change the port here, also update Cors:AllowedOrigins in the API appsettings
export const API_BASE_URL = 'http://localhost:5083';

export const REQUEST_TIMEOUT_MS = 20000;

// shown on the payslip header (address is optional, leave empty to hide it)
export const COMPANY = {
  name: 'Timelabs',
  address: '',
};
