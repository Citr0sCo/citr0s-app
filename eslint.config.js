// Flat config for ESLint 10 (the `.eslintrc.js` format is no longer supported).
// Only plugins already listed in package.json devDependencies are used, so this
// works with `yarn --frozen-lockfile` and adds no new dependencies.
const angular = require('@angular-eslint/eslint-plugin');
const tseslint = require('@typescript-eslint/eslint-plugin');
const tsParser = require('@typescript-eslint/parser');

const browserGlobals = {
    AbortController: 'readonly',
    AbortSignal: 'readonly',
    Blob: 'readonly',
    ClipboardEvent: 'readonly',
    CustomEvent: 'readonly',
    Document: 'readonly',
    Element: 'readonly',
    Event: 'readonly',
    EventTarget: 'readonly',
    File: 'readonly',
    FileReader: 'readonly',
    FormData: 'readonly',
    HTMLElement: 'readonly',
    HTMLAnchorElement: 'readonly',
    HTMLImageElement: 'readonly',
    Headers: 'readonly',
    Image: 'readonly',
    KeyboardEvent: 'readonly',
    MouseEvent: 'readonly',
    MutationObserver: 'readonly',
    Node: 'readonly',
    NodeList: 'readonly',
    PerformanceObserver: 'readonly',
    PointerEvent: 'readonly',
    Request: 'readonly',
    Response: 'readonly',
    Storage: 'readonly',
    TextDecoder: 'readonly',
    TextEncoder: 'readonly',
    URL: 'readonly',
    URLSearchParams: 'readonly',
    WebSocket: 'readonly',
    XMLHttpRequest: 'readonly',
    atob: 'readonly',
    btoa: 'readonly',
    clearInterval: 'readonly',
    clearTimeout: 'readonly',
    console: 'readonly',
    crypto: 'readonly',
    document: 'readonly',
    fetch: 'readonly',
    history: 'readonly',
    indexedDB: 'readonly',
    localStorage: 'readonly',
    location: 'readonly',
    matchMedia: 'readonly',
    navigator: 'readonly',
    performance: 'readonly',
    queueMicrotask: 'readonly',
    requestAnimationFrame: 'readonly',
    sessionStorage: 'readonly',
    setInterval: 'readonly',
    setTimeout: 'readonly',
    structuredClone: 'readonly',
    window: 'readonly'
};

const es2022Globals = {
    Array: 'readonly',
    ArrayBuffer: 'readonly',
    BigInt: 'readonly',
    Boolean: 'readonly',
    Date: 'readonly',
    Error: 'readonly',
    Function: 'readonly',
    JSON: 'readonly',
    Map: 'readonly',
    Math: 'readonly',
    Number: 'readonly',
    Object: 'readonly',
    Promise: 'readonly',
    Proxy: 'readonly',
    RangeError: 'readonly',
    Reflect: 'readonly',
    RegExp: 'readonly',
    Set: 'readonly',
    String: 'readonly',
    Symbol: 'readonly',
    TypeError: 'readonly',
    WeakMap: 'readonly',
    WeakSet: 'readonly',
    decodeURI: 'readonly',
    decodeURIComponent: 'readonly',
    encodeURI: 'readonly',
    encodeURIComponent: 'readonly',
    globalThis: 'readonly',
    isFinite: 'readonly',
    isNaN: 'readonly',
    parseFloat: 'readonly',
    parseInt: 'readonly',
    undefined: 'readonly'
};

module.exports = [
    {
        ignores: ['dist/**', 'coverage/**', '.angular/**', 'node_modules/**']
    },
    {
        files: ['**/*.ts'],
        languageOptions: {
            parser: tsParser,
            parserOptions: {
                ecmaVersion: 2022,
                sourceType: 'module'
            },
            globals: { ...es2022Globals, ...browserGlobals }
        },
        plugins: {
            '@typescript-eslint': tseslint,
            '@angular-eslint': angular
        },
        rules: {
            ...tseslint.configs['flat/recommended'].reduce((acc, cfg) => ({ ...acc, ...(cfg.rules || {}) }), {}),
            ...angular.configs.recommended.rules,
            // This app is NgModule-based (AppModule declares both components and bootstrap
            // goes through the module), so opting out of standalone is deliberate. Migrating
            // to standalone is an architectural change, not a lint fix.
            '@angular-eslint/prefer-standalone': 'off'
        }
    },
    {
        files: ['**/*.spec.ts'],
        languageOptions: {
            globals: {
                ...es2022Globals,
                ...browserGlobals,
                afterEach: 'readonly',
                beforeEach: 'readonly',
                describe: 'readonly',
                expect: 'readonly',
                fail: 'readonly',
                fdescribe: 'readonly',
                fit: 'readonly',
                it: 'readonly',
                jasmine: 'readonly',
                pending: 'readonly',
                spyOn: 'readonly',
                spyOnProperty: 'readonly',
                xdescribe: 'readonly',
                xit: 'readonly'
            }
        }
    }
];
