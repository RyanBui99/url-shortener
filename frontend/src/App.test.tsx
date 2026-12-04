import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import App from './App'

test('renders the create heading and the URL input', () => {
  render(<App />)

  expect(screen.getByRole('heading', { level: 1, name: 'Shorten a long link' })).not.toBeNull()
  expect(screen.getByLabelText('Long URL')).not.toBeNull()
})
