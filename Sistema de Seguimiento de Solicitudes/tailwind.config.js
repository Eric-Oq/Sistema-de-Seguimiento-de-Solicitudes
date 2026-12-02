/** @type {import('tailwindcss').Config} */
const tailwindcssMotion = require('tailwindcss-motion');
const headerEnter = {
    '0%': { opacity: '0', transform: 'translate3d(0, -12px, 0)' },
    '100%': { opacity: '1', transform: 'translate3d(0, 0, 0)' }
};

module.exports = {
    content: [
        "./App.razor",
        "./Layout/**/*.razor",
        "./Pages/**/*.razor",
        "./Services/**/*.razor",
        "./wwwroot/index.html"
    ],
    theme: {
        extend: {
            keyframes: {
                'balance-tilt': {
                    '0%, 100%': { transform: 'rotate(-5deg)' },
                    '50%': { transform: 'rotate(5deg)' }
                },
                'balance-pan': {
                    '0%, 100%': { transform: 'rotate(5deg)' },
                    '50%': { transform: 'rotate(-5deg)' }
                },
                'login-error-shake': {
                    '0%, 100%': { transform: 'translateX(0)' },
                    '20%, 60%': { transform: 'translateX(-5px)' },
                    '40%, 80%': { transform: 'translateX(5px)' }
                },
                'login-alert-bounce': {
                    '0%': { transform: 'translateY(-6px)' },
                    '55%': { transform: 'translateY(3px)' },
                    '80%': { transform: 'translateY(-2px)' },
                    '100%': { transform: 'translateY(0)' }
                },
                'sidebar-enter': {
                    '0%': { opacity: '0', transform: 'translate3d(-12px, 0, 0)' },
                    '100%': { opacity: '1', transform: 'translate3d(0, 0, 0)' }
                },
                'header-enter': headerEnter,
                'header-enter-replay': headerEnter
            },
            animation: {
                'balance-tilt': 'balance-tilt 5s ease-in-out infinite',
                'balance-pan': 'balance-pan 5s ease-in-out infinite',
                'login-error-shake': 'login-error-shake 0.6s ease-in-out',
                'login-alert-bounce': 'login-alert-bounce 0.5s ease-out',
                'sidebar-enter': 'sidebar-enter 800ms ease-out backwards',
                'header-enter': 'header-enter 800ms ease-out backwards',
                'header-enter-replay': 'header-enter-replay 800ms ease-out backwards'
            },
            colors: {
                brand: {
                    50: '#f1f8f8',
                    100: '#dceeee',
                    200: '#bce0e0',
                    300: '#8ec9ca',
                    400: '#58abad',
                    500: '#2c8689',
                    600: '#247277',
                    700: '#1d5c62',
                    800: '#163644',
                    900: '#112935',
                    950: '#0b1c26'
                },
                pro: {
                    bg: '#f4f6f7',
                    card: '#ffffff',
                    primary: '#247277',
                    dark: '#163644'
                }
            }
        },
    },
    plugins: [tailwindcssMotion],
}