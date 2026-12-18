import { configureStore, createSlice } from '@reduxjs/toolkit';
export const TOPICS = [
  'EnvironmentFilesSetup', 'ControlledComponent', 'UncontrolledComponent', 'ReactFragments', 'CustomHooksImplementation',
  'RenderPropsAndHOCInClassAndFunctionalComponent', 'DomManipulationUsingRefsAndForwardingRefs', 'ProtectedRoutes',
  'JavaScriptCookiesVsLocalStorageVsSessionStorage', 'StateManagementUsingReduxWithReduxToolkit',
  'ImplementPureComponentByExtendingPureComponentClass', 'ImplementPureComponentByUsingMemo', 'CodeSplittingAndLazyLoading', 'DebugReactApp',
];
const validTopic = id => Number.isInteger(id) && id >= 1 && id <= TOPICS.length;
const initial = () => ({ selected: 1, practiced: {} });
const slice = createSlice({
  name: 'learning', initialState: initial,
  reducers: {
    selectTopic(state, action) { if (validTopic(action.payload)) state.selected = action.payload; },
    markPracticed(state, action) { const { id, done } = action.payload || {}; if (validTopic(id) && typeof done === 'boolean') state.practiced[id] = done; },
    resetLearning: initial,
  },
});
export const { selectTopic, markPracticed, resetLearning } = slice.actions;
export const learningReducer = slice.reducer;
export const selectPracticeCount = state => Object.values(state.learning.practiced).filter(Boolean).length;
export function createLearningStore() { return configureStore({ reducer: { learning: learningReducer }, devTools: import.meta.env.DEV }); }
