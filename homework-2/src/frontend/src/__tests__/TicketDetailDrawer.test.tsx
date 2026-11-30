import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { TicketDetailDrawer } from '../components/TicketDetailDrawer';
import type { Ticket } from '../types/ticket';

const SAMPLE_TICKET: Ticket = {
  id: '11111111-1111-1111-1111-111111111111',
  customer_id: 'CUST-1',
  customer_email: 'alice@example.com',
  customer_name: 'Alice Johnson',
  subject: 'Crash on CSV export',
  description: 'Export throws 500 error in Chrome.',
  category: 'technical_issue',
  priority: 'urgent',
  status: 'in_progress',
  created_at: '2026-11-27T10:00:00Z',
  updated_at: '2026-11-27T10:05:00Z',
  resolved_at: null,
  assigned_to: 'agent_sam',
  tags: ['export', '500'],
  metadata: { source: 'web_form', browser: 'Chrome 130', device_type: 'desktop' },
  classification_confidence: 0.91,
  classification_reasoning: 'Matched error and crash keywords.',
  classification_keywords: ['crash', '500'],
  classification_overridden: true,
};

describe('TicketDetailDrawer', () => {
  it('renders classification confidence, reasoning, metadata, override badge, and triggers actions', async () => {
    const user = userEvent.setup();
    const onAutoClassify = vi.fn().mockResolvedValue(undefined);
    const onEdit = vi.fn();
    const onClose = vi.fn();

    render(
      <TicketDetailDrawer
        ticket={SAMPLE_TICKET}
        onClose={onClose}
        onEdit={onEdit}
        onAutoClassify={onAutoClassify}
        classifying={false}
      />,
    );

    expect(screen.getByText('91%')).toBeInTheDocument();
    expect(screen.getByText(/Matched error and crash keywords/)).toBeInTheDocument();
    expect(screen.getByText('Manual Override')).toBeInTheDocument();
    expect(screen.getByText(/web_form/)).toBeInTheDocument();
    expect(screen.getByText('#export')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Run Auto-Classify' }));
    expect(onAutoClassify).toHaveBeenCalledWith(SAMPLE_TICKET);

    await user.click(screen.getByRole('button', { name: 'Edit Ticket' }));
    expect(onEdit).toHaveBeenCalledWith(SAMPLE_TICKET);

    await user.click(screen.getByLabelText('Close detail panel'));
    expect(onClose).toHaveBeenCalledTimes(1);
  });
});
