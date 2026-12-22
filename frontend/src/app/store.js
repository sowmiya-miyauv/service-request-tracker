import { configureStore } from '@reduxjs/toolkit';
import requestsReducer from '../features/requests/requestsSlice';

const store = configureStore({
  reducer: {
    requests: requestsReducer,
  },
});

export default store;
