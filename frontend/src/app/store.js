import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import requestsReducer from '../features/requests/requestsSlice';

const store = configureStore({
  reducer: {
    auth: authReducer,
    requests: requestsReducer,
  },
});

export default store;
